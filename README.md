# Đề Tài 10 — Hệ Thống Đấu Giá Trực Tuyến (Online Auction System)

Giải pháp được thiết kế dựa trên kiến trúc tham chiếu từ [AutoBid](https://github.com/slimedemon/AutoBid.git) (.NET Microservices, gRPC, MassTransit + RabbitMQ, SignalR, EF Core + PostgreSQL, Docker Compose) và tuân thủ chặt chẽ kiến trúc + API tối thiểu của **Đề tài 10**.

## 1. Kiến trúc hệ thống

```text
Bidder Clients ──(HTTP REST)──> Auction API ──(gRPC: ValidateBid)──> Bid Validation Service
      ▲                              │
      │ (SignalR)                    │ (Publish: BidAccepted, AuctionEnded)
      │                              ▼
  Auction Hub <────────────────── RabbitMQ ──────────────────> Audit Worker
                                                                    │
                                                                    ▼
                                                                Database
```

### Cấu trúc thư mục
- `docs/LICH_TRINH_8_TUAN.md`: Lịch trình 8 tuần (mỗi tuần hoàn thành 1 chức năng chính).
- `src/Contracts`: Shared event contracts (`BidAccepted`, `AuctionEnded`), `AuctionStatus`, và gRPC Proto (`Protos/bid_validation.proto`).
- `src/AuctionApi`: REST API quản lý phiên đấu giá, tiếp nhận lượt trả giá, gọi `BidValidationService` qua gRPC, lưu giá hợp lệ với optimistic concurrency, phát sự kiện qua RabbitMQ, và tự động đóng phiên hết hạn (`AuctionClosingBackgroundService`).
- `src/BidValidationService`: gRPC Server độc lập kiểm tra tính hợp lệ của lượt trả giá (`ValidateBid`).
- `src/AuctionHub`: SignalR Hub (`/hubs/auction`) nhận sự kiện từ RabbitMQ và phát realtime tới các client đang theo dõi group `auction:{auctionId}`.
- `src/AuditWorker`: Background Worker tiêu thụ sự kiện `BidAccepted` và `AuctionEnded` từ RabbitMQ để lưu `BidHistories` và `AuditLogs` vào Database.
- `src/WebClient`: Giao diện Web Bidder Client (`index.html`) kết nối REST API và SignalR.
- `tests/OnlineAuction.Tests`: Bộ kiểm thử tự động cho toàn bộ 8 tuần / 8 chức năng chính.

## 2. Danh sách API chính

| Method | Endpoint | Mô tả |
|---|---|---|
| `POST` | `/auctions` | Tạo phiên đấu giá mới |
| `GET` | `/auctions` | Tra cứu danh sách phiên đấu giá (lọc `?status=`, `?search=`) |
| `GET` | `/auctions/{id}` | Xem chi tiết một phiên đấu giá |
| `POST` | `/auctions/{id}/bids` | Gửi mức giá mới (gọi gRPC sang `BidValidationService` -> lưu -> publish `BidAccepted`) |
| `GET` | `/auctions/{id}/bids` | Tra cứu lịch sử các lượt trả giá |
| `POST` | `/auctions/{id}/close` | Chốt phiên đấu giá thủ công và xác định người thắng |
| `GET` | `/auctions/{id}/result` | Tra cứu kết quả phiên đấu giá & người thắng cuộc |
| `GET` | `/auctions/{id}/audit` | Tra cứu nhật ký kiểm toán sự kiện của phiên |

## 3. Hướng dẫn chạy hệ thống

### Cách 1: Chạy toàn bộ bằng Docker Compose
```bash
docker compose up -d --build
```
Sau khi khởi động:
- **Web Client (Bidder UI)**: http://localhost:3000 (mở nhiều tab với tên bidder khác nhau để test realtime)
- **Auction API**: http://localhost:5101
- **Bid Validation Service (gRPC HTTP/2)**: http://localhost:5102
- **Auction Hub (SignalR)**: http://localhost:5103/hubs/auction
- **RabbitMQ Management UI**: http://localhost:15672 (`guest` / `guest`)
- **PostgreSQL**: `localhost:5432` (`postgres` / `postgrespw`, DB: `AuctionDb`)

### Cách 2: Chạy kiểm thử tự động (.NET 10)
```bash
dotnet test OnlineAuction.sln
```
