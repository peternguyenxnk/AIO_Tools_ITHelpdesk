# Giám sát tập trung AIO + Grafana trong mạng local

Mô hình chạy hoàn toàn trong LAN: không cần public IP, không cần
domain, không mở port ra internet.

```text
Máy Windows chạy AIO Tools (tab Giám sát tập trung)
  -> HTTP POST JSON + Bearer token, cổng 8088
  -> VM Ubuntu: API nhận dữ liệu -> PostgreSQL -> Grafana cổng 3000
  -> Máy IT mở trình duyệt xem dashboard
```

Ví dụ IP server trong tài liệu này: `192.168.1.10`. Thay bằng IP
tĩnh thật của VM trong LAN của bạn.

## 1. Server cần chạy gì

Một VM Ubuntu Server 22.04.5 trên Proxmox, IP tĩnh trong LAN.
Trên VM cài Docker Engine + compose plugin, chép thư mục `server/`
của dự án lên VM, ví dụ `/opt/aio-monitoring`.

Ba container chạy bằng một lệnh:

| Container | Cổng | Việc |
|---|---|---|
| API nhận dữ liệu | 8088 | Nhận inventory từ client, kiểm tra token |
| PostgreSQL | không mở ra ngoài | Lưu dữ liệu, chỉ API/Grafana trong Docker truy cập |
| Grafana | 3000 | Dashboard AIO Fleet Overview |

Lệnh triển khai trên server:

```bash
cd /opt/aio-monitoring
cp .env.example .env
nano .env
docker compose up -d --build
docker compose ps
```

Trong `.env` đặt chuỗi ngẫu nhiên dài cho:

- `POSTGRES_PASSWORD`: mật khẩu database.
- `INGEST_TOKEN`: token client dùng khi gửi dữ liệu.
- `GRAFANA_ADMIN_PASSWORD`: mật khẩu admin Grafana.

Firewall VM chỉ cho LAN vào 2 cổng (thay subnet cho đúng mạng bạn):

```bash
sudo ufw allow from 192.168.1.0/24 to any port 3000 proto tcp
sudo ufw allow from 192.168.1.0/24 to any port 8088 proto tcp
```

Kiểm tra API sống:

```bash
curl http://192.168.1.10:8088/health
```

Kết quả đúng: `{"ok": true}`.

Xem dashboard: mở `http://192.168.1.10:3000`, đăng nhập bằng
`GRAFANA_ADMIN_USER` / `GRAFANA_ADMIN_PASSWORD`, vào thư mục
**AIO Monitoring > AIO Fleet Overview**. Dashboard trống cho đến
khi client đầu tiên gửi dữ liệu.

Backup database:

```bash
docker compose exec db pg_dump -U monitoring monitoring > backup.sql
```

## 2. Client cần chạy gì

Mỗi máy Windows chỉ chạy chính AIO Tools (`Optimizer.exe`).
Không cài Zabbix Agent, không cài fleetd/osquery, không mở cổng
inbound trên client. Dữ liệu đi một chiều từ client lên server.

Trong tab **Giám sát tập trung**, cấu hình một lần:

```text
Endpoint API:  http://192.168.1.10:8088/api/v1/inventory
Grafana URL:   http://192.168.1.10:3000
Nhóm máy:      ví dụ KeToan, IT, VanPhong
API token:     giá trị INGEST_TOKEN trong .env của server
Chu kỳ gửi:    60 phút
```

Bấm **Lưu cấu hình** (token được lưu bằng DPAPI), **Xem dữ liệu
sẽ gửi** để kiểm tra đúng JSON rời khỏi máy, rồi **Gửi ngay**.
Máy sẽ xuất hiện trên dashboard Grafana.

## 3. Dữ liệu client gửi

Hostname, nhóm máy, hãng/model/serial, CPU, RAM từng thanh, ổ đĩa,
GPU, phiên bản Windows, toàn bộ phần mềm đã cài (tên, version,
publisher), trạng thái license Windows/Office kèm chỉ 5 ký tự
cuối của product key, uptime, trạng thái chờ restart, trạng thái
Print Spooler, dung lượng trống từng ổ, địa chỉ IP.

Không gửi tài liệu, email, lịch sử trình duyệt hay product key đầy đủ.

## 4. Giới hạn hiện tại

- Client gửi khi bấm **Gửi ngay**; gửi tự động định kỳ bằng Task
  Scheduler là giai đoạn tiếp theo, để Grafana phát hiện máy offline.
- HTTP không mã hóa: chỉ dùng trong LAN/VPN tin cậy. Không forward
  cổng 3000/8088 ra internet.
- Chưa có cảnh báo Telegram/Jira và chưa giám sát router/switch/
  VPN/Gsea; phần đó cần collector phía server riêng.
