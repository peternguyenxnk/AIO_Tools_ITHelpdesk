import json, os
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
import psycopg2
from psycopg2.extras import Json

TOKEN = os.environ.get("INGEST_TOKEN", "")
DSN = os.environ["DATABASE_URL"]

SCHEMA = """
CREATE TABLE IF NOT EXISTS devices(
 agent_id TEXT PRIMARY KEY, hostname TEXT, device_group TEXT,
 manufacturer TEXT, model TEXT, serial_number TEXT,
 total_ram_bytes BIGINT, logged_on_user TEXT, ip_addresses JSONB,
 os_caption TEXT, os_version TEXT, os_build TEXT,
 first_seen TIMESTAMPTZ DEFAULT now(), last_seen TIMESTAMPTZ DEFAULT now());
CREATE TABLE IF NOT EXISTS snapshots(
 id BIGSERIAL PRIMARY KEY, agent_id TEXT, event_id TEXT UNIQUE,
 sent_at TIMESTAMPTZ, received_at TIMESTAMPTZ DEFAULT now(),
 payload JSONB);
CREATE TABLE IF NOT EXISTS software_current(
 agent_id TEXT, name TEXT, version TEXT, publisher TEXT,
 install_date TEXT, PRIMARY KEY(agent_id,name,version));
CREATE TABLE IF NOT EXISTS licenses_current(
 agent_id TEXT, product TEXT, description TEXT, license_status INT,
 license_status_text TEXT, partial_key_last5 TEXT,
 PRIMARY KEY(agent_id,product,partial_key_last5));
CREATE TABLE IF NOT EXISTS metrics(
 id BIGSERIAL PRIMARY KEY, agent_id TEXT, received_at TIMESTAMPTZ DEFAULT now(),
 uptime_hours DOUBLE PRECISION, pending_reboot BOOLEAN,
 print_spooler TEXT, volumes JSONB);
"""

def conn():
    c = psycopg2.connect(DSN); c.autocommit = True; return c

with conn() as c, c.cursor() as cur:
    cur.execute(SCHEMA)

class H(BaseHTTPRequestHandler):
    def log_message(self, *a): pass
    def send_json(self, code, obj):
        body = json.dumps(obj).encode()
        self.send_response(code)
        self.send_header("Content-Type", "application/json")
        self.send_header("Content-Length", str(len(body)))
        self.end_headers(); self.wfile.write(body)
    def do_GET(self):
        if self.path == "/health":
            self.send_json(200, {"ok": True})
        else:
            self.send_json(404, {"error": "not found"})
    def do_POST(self):
        if self.path != "/api/v1/inventory":
            return self.send_json(404, {"error": "not found"})
        if not TOKEN or self.headers.get("Authorization") != "Bearer " + TOKEN:
            return self.send_json(401, {"error": "invalid token"})
        try:
            length = int(self.headers.get("Content-Length", "0"))
            if length <= 0 or length > 5_000_000:
                return self.send_json(413, {"error": "bad size"})
            p = json.loads(self.rfile.read(length))
            d = p["device"]; agent = d["agentId"]
            with conn() as c, c.cursor() as cur:
                cur.execute("""INSERT INTO snapshots(agent_id,event_id,sent_at,payload)
                    VALUES(%s,%s,%s,%s) ON CONFLICT(event_id) DO NOTHING""",
                    (agent, p.get("eventId"), p.get("sentAtUtc"), Json(p)))
                if cur.rowcount == 0:
                    return self.send_json(200, {"ok": True, "duplicate": True})
                o = p.get("os", {})
                cur.execute("""INSERT INTO devices(agent_id,hostname,device_group,
                    manufacturer,model,serial_number,total_ram_bytes,logged_on_user,
                    ip_addresses,os_caption,os_version,os_build,last_seen)
                    VALUES(%s,%s,%s,%s,%s,%s,%s,%s,%s,%s,%s,%s,now())
                    ON CONFLICT(agent_id) DO UPDATE SET hostname=EXCLUDED.hostname,
                    device_group=EXCLUDED.device_group,manufacturer=EXCLUDED.manufacturer,
                    model=EXCLUDED.model,serial_number=EXCLUDED.serial_number,
                    total_ram_bytes=EXCLUDED.total_ram_bytes,
                    logged_on_user=EXCLUDED.logged_on_user,
                    ip_addresses=EXCLUDED.ip_addresses,os_caption=EXCLUDED.os_caption,
                    os_version=EXCLUDED.os_version,os_build=EXCLUDED.os_build,
                    last_seen=now()""",
                    (agent,d.get("hostname"),d.get("group"),d.get("manufacturer"),
                     d.get("model"),d.get("serialNumber"),d.get("totalRamBytes"),
                     d.get("loggedOnUser"),Json(d.get("ipAddresses",[])),
                     o.get("caption"),o.get("version"),o.get("build")))
                cur.execute("DELETE FROM software_current WHERE agent_id=%s",(agent,))
                for s in p.get("software",[]):
                    cur.execute("""INSERT INTO software_current VALUES(%s,%s,%s,%s,%s)
                        ON CONFLICT DO NOTHING""",
                        (agent,s.get("name"),s.get("version") or "",
                         s.get("publisher"),s.get("installDate")))
                cur.execute("DELETE FROM licenses_current WHERE agent_id=%s",(agent,))
                for s in p.get("licenses",[]):
                    cur.execute("""INSERT INTO licenses_current VALUES(%s,%s,%s,%s,%s,%s)
                        ON CONFLICT DO NOTHING""",
                        (agent,s.get("product"),s.get("description"),
                         s.get("licenseStatus"),s.get("licenseStatusText"),
                         s.get("partialKeyLast5") or ""))
                m = p.get("metrics",{})
                cur.execute("""INSERT INTO metrics(agent_id,uptime_hours,
                    pending_reboot,print_spooler,volumes) VALUES(%s,%s,%s,%s,%s)""",
                    (agent,m.get("uptimeHours"),m.get("pendingReboot"),
                     m.get("printSpooler"),Json(m.get("volumes",[]))))
            self.send_json(200, {"ok": True, "agentId": agent,
                "software": len(p.get("software",[])),
                "licenses": len(p.get("licenses",[]))})
        except Exception as e:
            self.send_json(400, {"error": str(e)})

ThreadingHTTPServer(("0.0.0.0", 8088), H).serve_forever()
