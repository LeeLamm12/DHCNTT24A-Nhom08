# User stories

Các user story dưới đây được chép từ Phụ lục A của Bản phác thảo BTL IN4211 – LabDesk. Mỗi story có một tiêu chí chấp nhận cho luồng thành công và một tiêu chí cho trường hợp bị từ chối.

## US-01 — Quét tem QR (Student, Lecturer)

**User story:** Là người dùng, tôi muốn quét tem QR trên máy để mở nhanh form báo hỏng với thông tin máy điền sẵn.

- **Given** tem hợp lệ, **When** quét, **Then** nhận mã máy, phòng và trạng thái (200).
- **Given** tem bị sửa hoặc đã thu hồi, **When** quét, **Then** bị từ chối (400).

## US-02 — Tạo phiếu báo hỏng (Student, Lecturer)

**User story:** Là người báo, tôi muốn tạo phiếu báo hỏng để KTV biết máy nào hỏng và hỏng gì.

- **Given** máy đang dùng và dữ liệu hợp lệ, **When** gửi phiếu, **Then** phiếu ở trạng thái New, có hạn xử lý theo ưu tiên (201).
- **Given** máy đã ngừng sử dụng, **When** gửi phiếu, **Then** bị từ chối (400).

## US-03 — Xem phiếu của mình (Student, Lecturer)

**User story:** Là người báo, tôi muốn xem danh sách và trạng thái phiếu của mình để biết tiến độ.

- **Given** tôi có 3 phiếu, **When** xem danh sách, **Then** chỉ thấy 3 phiếu của tôi.
- **Given** phiếu của người khác, **When** tôi xem chi tiết, **Then** trả 404.

## US-04 — Huỷ phiếu chưa xử lý (Student, Lecturer)

**User story:** Là người báo, tôi muốn huỷ phiếu khi chưa được xử lý để tránh làm phiền KTV khi tôi báo nhầm.

- **Given** phiếu New, **When** tôi huỷ, **Then** phiếu chuyển Cancelled.
- **Given** phiếu InProgress, **When** tôi huỷ, **Then** bị từ chối (409).

## US-05 — Đóng hoặc mở lại phiếu đã xử lý (Student, Lecturer)

**User story:** Là người báo, tôi muốn xác nhận đóng hoặc yêu cầu mở lại phiếu đã xử lý xong để chắc máy đã được sửa.

- **Given** phiếu Resolved, **When** tôi đóng, **Then** phiếu Closed; **When** tôi mở lại kèm lý do, **Then** phiếu InProgress với hạn mới.
- **Given** phiếu đã mở lại 2 lần, **When** mở lại lần 3, **Then** bị từ chối (409).

## US-06 — Nhận phiếu được giao và phiếu mới (Technician)

**User story:** Là KTV, tôi muốn xem phiếu được giao và phiếu mới chưa ai nhận để chủ động nhận việc.

- **Given** phiếu New chưa giao, **When** tôi nhận về mình, **Then** phiếu Assigned cho tôi.
- **Given** phiếu giao cho KTV khác, **When** tôi bắt đầu xử lý, **Then** bị từ chối (403).

## US-07 — Báo đã xử lý xong (Technician)

**User story:** Là KTV, tôi muốn báo đã xử lý xong kèm ghi chú để người báo biết kết quả.

- **Given** phiếu InProgress của tôi, **When** báo xong kèm ghi chú, **Then** phiếu Resolved.
- **Given** thiếu ghi chú, **When** báo xong, **Then** bị từ chối (400).

## US-08 — Từ chối phiếu không hợp lệ (Admin, Technician)

**User story:** Là người xử lý, tôi muốn từ chối phiếu không hợp lệ kèm lý do để không mất công xử lý phiếu sai.

- **Given** phiếu New, Assigned hoặc InProgress, **When** từ chối kèm lý do, **Then** phiếu Rejected.
- **Given** phiếu Closed, **When** từ chối, **Then** bị từ chối (409).

## US-09 — Quản lý phòng máy và máy (Admin)

**User story:** Là Admin, tôi muốn quản lý phòng máy và máy để danh mục luôn đúng.

- **Given** mã máy chưa có, **When** tạo máy, **Then** tạo được (201).
- **Given** phòng còn máy, **When** xoá phòng, **Then** bị từ chối (409).

## US-10 — Phát hành và thu hồi tem QR (Admin)

**User story:** Là Admin, tôi muốn phát hành và thu hồi tem QR của máy để tem luôn do hệ thống cấp.

- **Given** máy bất kỳ, **When** phát hành tem, **Then** nhận token mới và phiên bản tăng.
- **Given** tem cũ sau khi phát hành tem mới, **When** quét tem cũ, **Then** bị từ chối (400).

## US-11 — Điều phối phiếu (Admin)

**User story:** Là Admin, tôi muốn giao hoặc đổi KTV và nâng ưu tiên để điều phối việc.

- **Given** người nhận là KTV, **When** giao, **Then** phiếu Assigned; **Given** người nhận không phải KTV, **When** giao, **Then** 400.
- **Given** phiếu đang mở, **When** đổi ưu tiên, **Then** hạn xử lý tính lại.

## US-12 — Xem phiếu trễ và báo cáo (Admin)

**User story:** Là Admin, tôi muốn xem phiếu trễ và báo cáo để giám sát chất lượng xử lý.

- **Given** có phiếu quá hạn, **When** lọc overdue=true, **Then** phiếu hiện trong danh sách.
- **Given** tôi là Student, **When** gọi báo cáo, **Then** bị từ chối (403).

## US-13 — Tự động đánh dấu phiếu trễ (Hệ thống)

**User story:** Là hệ thống, tôi tự đánh dấu phiếu trễ để mọi người thấy phiếu nào quá hạn.

- **Given** phiếu đang mở và quá hạn, **When** đến lượt quét, **Then** IsOverdue = true đúng một lần.
- **Given** phiếu Resolved quá hạn, **When** quét, **Then** không bị đánh dấu.
