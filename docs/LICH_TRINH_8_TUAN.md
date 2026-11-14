# Lịch Trình 8 Tuần Thực Hiện Đề Tài 10: Hệ Thống Đấu Giá Trực Tuyến

Tham chiếu kiến trúc từ repository mẫu [AutoBid](https://github.com/slimedemon/AutoBid.git) (.NET Microservices, gRPC, MassTransit + RabbitMQ, SignalR, EF Core + PostgreSQL, Docker Compose) và điều chỉnh đúng theo kiến trúc tối thiểu của **Đề tài 10**.

## Tổng quan kiến trúc hệ thống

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

### Các thành phần chính
1. **`src/Contracts`**: Shared event contracts (`BidAccepted`, `AuctionEnded`) và gRPC Proto (`bid_validation.proto`).
2. **`src/AuctionApi`**: REST API tiếp nhận tạo/tra cứu phiên đấu giá và nhận lượt trả giá; gọi `BidValidationService` qua gRPC; cập nhật giá hiện tại và phát sự kiện qua RabbitMQ; chạy worker đóng phiên hết hạn.
3. **`src/BidValidationService`**: Dịch vụ gRPC độc lập kiểm tra tính hợp lệ của lượt trả giá.
4. **`src/AuctionHub`**: SignalR Hub kết nối với RabbitMQ để đẩy cập nhật giá và kết quả đấu giá theo thời gian thực tới các client đang theo dõi phiên.
5. **`src/AuditWorker`**: Background Worker tiêu thụ sự kiện từ RabbitMQ để lưu lịch sử trả giá (`BidHistory`) và nhật ký sự kiện (`AuditLogs`) vào Database.
6. **`src/WebClient`**: Giao diện Bidder Client (HTML/JS + SignalR client) để tạo phiên, theo dõi realtime, trả giá và xem kết quả.

---

## Lịch trình chi tiết 8 tuần (Mỗi tuần 1 chức năng chính)

| Tuần | Chức năng chính | Nội dung công việc & Thành phần | Kết quả bàn giao (Deliverables) |
|---|---|---|---|
| **Tuần 1** | **Chức năng 1:** Tạo và tra cứu phiên đấu giá | - Khởi tạo Solution `OnlineAuction.sln`, dự án `Contracts` và `AuctionApi`.<br>- Thiết kế CSDL (`Auction`, `BidHistory`, `AuditLog`) với dữ liệu tối thiểu: sản phẩm, thời gian bắt đầu/kết thúc, giá khởi điểm/hiện tại, người trả giá cao nhất, trạng thái.<br>- Xây dựng API `POST /auctions`, `GET /auctions`, `GET /auctions/{id}`.<br>- Cấu hình `docker-compose.yml` (PostgreSQL, RabbitMQ). | - Tạo được phiên đấu giá mới và tra cứu danh sách / chi tiết phiên qua REST API.<br>- Unit & Integration test cho Auction CRUD. |
| **Tuần 2** | **Chức năng 2:** Tham gia theo dõi một phiên đấu giá đang mở | - Khởi tạo dịch vụ `AuctionHub` với ASP.NET Core SignalR (`/hubs/auction`).<br>- Cài đặt `JoinAuction(auctionId)` và `LeaveAuction(auctionId)` theo SignalR Group.<br>- Xây dựng giao diện `WebClient` cho phép nhiều trình duyệt/client kết nối và theo dõi phiên đấu giá đang mở. | - Client kết nối SignalR thành công, tham gia/rời phòng theo dõi phiên đấu giá theo `auctionId`. |
| **Tuần 3** | **Chức năng 3:** Gửi mức giá mới qua REST API | - Xây dựng endpoint `POST /auctions/{id}/bids` và `GET /auctions/{id}/bids` trong `AuctionApi`.<br>- Tạo DTO `PlaceBidRequest`, `BidDto`, kiểm tra hợp lệ đầu vào cơ bản (tên người trả giá, mức giá > 0).<br>- Tích hợp form gửi mức giá trên `WebClient`. | - Client gửi được yêu cầu trả giá mới lên `POST /auctions/{id}/bids` và đọc danh sách lượt trả giá qua `GET /auctions/{id}/bids`. |
| **Tuần 4** | **Chức năng 4:** Auction API gọi Bid Validation Service qua gRPC để kiểm tra lượt trả giá | - Định nghĩa `bid_validation.proto` với RPC `ValidateBid`.<br>- Khởi tạo service độc lập `BidValidationService` (gRPC Server).<br>- Kiểm tra các quy tắc: phiên tồn tại, đang trong thời gian mở (`StartTime <= now < EndTime`), trạng thái `Open`, người trả giá khác người bán, mức giá `>= StartingPrice` (lượt đầu) hoặc `>= CurrentPrice + MinIncrement`.<br>- Tích hợp `GrpcBidValidationClient` vào `AuctionApi`. | - `AuctionApi` gọi thành công `BidValidationService` qua gRPC; trả về HTTP 400 kèm lý do chi tiết nếu lượt trả giá không hợp lệ. |
| **Tuần 5** | **Chức năng 5:** Lưu mức giá hợp lệ và phát sự kiện `BidAccepted` qua RabbitMQ | - Khi gRPC xác nhận hợp lệ, `AuctionApi` cập nhật nguyên tử `CurrentPrice`, `CurrentHighestBidder`, `UpdatedAt` vào Database (có kiểm soát concurrency/version tránh race condition).<br>- Cấu hình MassTransit + RabbitMQ trong `AuctionApi` để publish sự kiện `BidAccepted`. | - Giá hiện tại và người giữ giá cao nhất được lưu bền vững; sự kiện `BidAccepted` được phát lên RabbitMQ Exchange. |
| **Tuần 6** | **Chức năng 6:** Auction Hub nhận sự kiện và gửi mức giá mới đến các client bằng SignalR | - Cấu hình MassTransit + RabbitMQ Consumer (`BidAcceptedConsumer`) trong `AuctionHub` với queue riêng.<br>- Khi nhận `BidAccepted`, `AuctionHub` gửi sự kiện realtime qua SignalR tới tất cả client trong group `auction:{auctionId}`.<br>- Cập nhật `WebClient` tự động hiển thị giá mới, người trả giá và thông báo realtime. | - Khi một client trả giá thành công, toàn bộ các client khác đang mở phiên đó thấy giá mới cập nhật tức thời qua SignalR. |
| **Tuần 7** | **Chức năng 7:** Audit Worker lưu lịch sử lượt trả giá và sự kiện kết thúc phiên | - Khởi tạo Worker Service `AuditWorker` kết nối RabbitMQ (queue riêng biệt so với `AuctionHub` để RabbitMQ fan-out tới cả 2 service) và Database.<br>- Cài đặt `BidAcceptedConsumer` để ghi `BidHistory` và `AuditLog`.<br>- Cài đặt `AuctionEndedConsumer` để ghi nhận sự kiện kết thúc phiên.<br>- Đảm bảo `GET /auctions/{id}/bids` và `GET /auctions/{id}/audit` trả về dữ liệu lịch sử chính xác. | - Lịch sử trả giá và nhật ký sự kiện được ghi độc lập bởi `AuditWorker` vào DB; tra cứu được đầy đủ qua API. |
| **Tuần 8** | **Chức năng 8:** Kết thúc phiên đấu giá, xác định người thắng và cho phép tra cứu kết quả | - Xây dựng `AuctionClosingWorker` (BackgroundService) tự động phát hiện phiên hết hạn (`EndTime <= UtcNow`), khóa phiên, xác định `Winner` & `WinningAmount` (kiểm tra `ReservePrice`), lưu DB và publish `AuctionEnded` qua RabbitMQ.<br>- Bổ sung `POST /auctions/{id}/close` (đóng phiên thủ công khi demo) và `GET /auctions/{id}/result` (tra cứu kết quả).<br>- `AuctionHub` đẩy thông báo người thắng realtime; `AuditWorker` ghi log kết thúc phiên.<br>- Chạy toàn bộ test tích hợp & hoàn thiện tài liệu chạy Docker/Local. | - Hệ thống tự động (hoặc thủ công) kết thúc phiên, xác định đúng người thắng, thông báo realtime và tra cứu được kết quả qua API & UI. |
