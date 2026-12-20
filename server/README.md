# AIO Central Monitoring server (Grafana)

## Server (Ubuntu 22.04.5 VM)
1. Install Docker Engine + compose plugin.
2. Copy this `server/` folder to the VM, e.g. `/opt/aio-monitoring`.
3. `cp .env.example .env` and replace every `change-me` value with a
   long random secret. `INGEST_TOKEN` is what AIO clients enter.
4. `docker compose up -d --build`
5. Open `http://<server-ip>:3000` (Grafana) and log in with
   `GRAFANA_ADMIN_USER` / `GRAFANA_ADMIN_PASSWORD`.
6. Dashboard **AIO Monitoring > AIO Fleet Overview** is provisioned
   automatically. It is empty until the first client sends data.

Ports: Grafana 3000, ingestion API 8088. PostgreSQL is not exposed
outside Docker. Allow 3000/8088 only from the management LAN/VPN.

## Client (AIO Tools)
Tab **Giám sát tập trung / Grafana**:
- Endpoint: `http://<server-ip>:8088/api/v1/inventory`
- Grafana URL: `http://<server-ip>:3000`
- API token: the `INGEST_TOKEN` value from `.env`
- Save, Preview Payload, then Send Now.

HTTP is unencrypted: trusted LAN/VPN only. For HTTPS, put the API
and Grafana behind a reverse proxy with a certificate whose SAN is
the server IP, or a real domain later.

## Data sent
Hostname, group, manufacturer/model/serial, RAM, CPU, disks, GPU,
Windows version, installed software (name/version/publisher),
Windows/Office license status with only the last 5 key characters,
uptime, pending reboot, spooler state, volume free space, IPs.
No documents, email, browser history or full product keys.

## Backup
`docker compose exec db pg_dump -U monitoring monitoring > backup.sql`
