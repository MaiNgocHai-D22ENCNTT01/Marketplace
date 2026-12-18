# Đối chiếu 25 Use Case của Marketplace

Ngày 17/12/2026. Đối chiếu danh sách Bảng 2.2, 25 bảng trong Đặc tả.docx và 13 đặc tả trọng tâm trong baocaovs1.docx. Phạm vi là mã nguồn ở máy Windows. Bảng dưới đây phân biệt chức năng có trong mã nguồn với những yêu cầu chưa có hoặc cần kiểm chứng thêm. Chưa triển khai lên Render.

| UC | Đã có hoặc đã bổ sung | Cần xác minh hoặc còn thiếu |
|---|---|---|
| UC01 · Đăng ký và đăng nhập | Đăng ký, tự đăng nhập, đăng xuất, giới hạn đăng nhập sai, OTP email khi có SMTP, đăng nhập và liên kết Google/Facebook khi có cấu hình OAuth | Kiểm tra OTP và OAuth với dịch vụ thật, đăng nhập qua số điện thoại |
| UC02 · Hồ sơ | Hồ sơ, avatar, ngày sinh, giới tính, địa chỉ, đổi và đặt lại mật khẩu | Thử khôi phục qua SMTP thật, xác minh số điện thoại |
| UC03 · Tìm sản phẩm | Tìm kiếm, bộ lọc, bán chạy, chia sẻ, 10 từ khóa | Lọc thương hiệu dựa vào khóa Brand trong thuộc tính biến thể. Dữ liệu cũ thiếu khóa này cần được bổ sung. |
| UC04 · Tìm bằng ảnh | Tìm ảnh nhiều vật thể, lọc tồn kho và trạng thái khi trả kết quả | Chưa đo 3–5 giây với AI thật. Bản hiện tại ẩn kết quả ≤ 50%, khác luồng gợi ý gần nhất dưới ngưỡng trong đặc tả. |
| UC05 · Gợi ý | Gợi ý theo hành vi, dự phòng, mua cùng, gợi ý trong giỏ | Đánh giá chất lượng gợi ý và cập nhật theo phiên |
| UC06 · Giỏ hàng và địa chỉ | Đổi biến thể, số lượng, sổ địa chỉ và chặn xóa địa chỉ dùng cho đơn đang xử lý | Kiểm tra hiển thị nhóm không khả dụng và giới hạn số lượng trên trình duyệt |
| UC07 · Đặt hàng | Chọn hàng, báo giá, voucher, phí vận chuyển, tách đơn và COD | Thanh toán trực tuyến và xử lý callback |
| UC08 · Quản lý đơn | Lọc đơn, hủy có lý do, xác nhận nhận hàng và theo dõi mã vận đơn, tự hoàn thành sau hạn | Chưa nhận hành trình tự động từ hãng vận chuyển |
| UC09 · Đánh giá | Kiểm tra đơn đã mua, sao, ảnh, MP4, bình luận, nhắc đánh giá, sửa một lần trong 30 ngày | Phát thử video trên nhiều trình duyệt và kiểm tra đúng mốc 30 ngày |
| UC10 · Hậu mãi | Ticket kèm ảnh, báo cáo shop | Tiền tạm giữ, hoàn tiền, tài khoản nhận tiền COD |
| UC11 · Đăng ký bán | Hồ sơ, kho, chứng từ, tài khoản nhận tiền và đồng ý điều khoản | Kiểm tra độ rõ, trùng số điện thoại và lưu khóa bảo vệ lâu dài |
| UC12 · Hồ sơ shop | Hồ sơ shop, logo và banner qua URL, thông báo, giới hạn đổi tên | Tải tệp trực tiếp và kiểm tra từ cấm |
| UC13 · Sản phẩm và kho | SKU, giá, tồn kho, tạo tổ hợp màu và cỡ, ảnh, bảo toàn lịch sử | Video, thử ảnh mới với chỉ mục AI |
| UC14 · Khuyến mãi | Voucher shop, giới hạn 90%, thời gian, lượt dùng, dừng sớm | Phạm vi sản phẩm, trùng lịch và hạn mức giảm tiền |
| UC15 · Giao hàng | Chuẩn bị hàng, in phiếu, nhập mã thật, giao hàng | API hãng vận chuyển và cập nhật từng chặng vận chuyển |
| UC16 · Phản hồi khách | Chat, trả lời một lần, duyệt hoặc chuyển tranh chấp, tự duyệt sau 3 ngày | Ảnh hoặc video phản biện từ người bán |
| UC17 · Thống kê shop | Doanh thu đơn hoàn thành, bán chạy, báo cáo theo ngày, lượt xem và xuất Excel | Phiên truy cập shop và đối soát cuối ngày |
| UC18 · Tài khoản | Lọc người dùng, đơn và lịch sử đăng nhập, khóa/mở khóa, bảo vệ Super Admin | Khóa có thời hạn và email thông báo |
| UC19 · Duyệt hồ sơ | Xem hồ sơ, duyệt, từ chối có lý do, nộp lại, kiểm tra trùng chứng từ | Kiểm thử trùng hồ sơ, duyệt đồng thời và cảnh báo trước khi bấm duyệt |
| UC20 · Kiểm duyệt | Khóa khác ẩn, mở khóa, kiểm duyệt đánh giá, tính lại điểm, ghi log | Khiếu nại sản phẩm và lọc nội dung bị báo cáo |
| UC21 · Danh mục | Danh mục cha con, chống chu trình, chặn xóa, thuộc tính bắt buộc | Ảnh danh mục và hiển thị cây nhiều cấp |
| UC22 · Tranh chấp | Quyết định hoàn toàn bộ, một phần hoặc từ chối, lưu nhật ký | Chuyển tiền thật và đối soát |
| UC23 · Báo cáo sàn | Báo cáo theo ngày, phí, tài khoản mới, Excel, in PDF qua trình duyệt | Bộ nhớ đệm khi nguồn dữ liệu lỗi |
| UC24 · Phân quyền | Nhóm quyền, gán tài khoản đã đăng ký, kiểm tra API, thu hồi tức thời | Tạo tài khoản mới, gửi email kích hoạt, nhiều nhóm mỗi người |
| UC25 · Cấu hình và nhật ký | Cấu hình phí và hạn, nhật ký có bộ lọc và phân trang | Lọc IP, kết quả lỗi, bảo vệ nhật ký ở cấp cơ sở dữ liệu |

## Các điểm cần lưu ý khi demo

- **Buyer** vào My orders sau khi người bán cập nhật DELIVERED. Nút yêu cầu trả hàng chỉ hiện trong hạn và trước khi người mua xác nhận đã nhận. Lựa chọn xác nhận hoàn thành mở chức năng đánh giá. Hạn trả hàng mặc định 7 ngày, nhưng hệ thống tự hoàn thành sau 3 ngày nếu không có khiếu nại. Vì vậy mốc đóng thực tế có thể sớm hơn 7 ngày.
- **Seller** vào Profile & vouchers để tạo mã theo giờ UTC. Bản hiện tại giới hạn giảm tối đa 90% trên giá trị hàng của shop. Phí minh họa nội bộ theo từng shop là Standard 0 ₫, Economy 10.000 ₫, Express 35.000 ₫. Chưa lấy báo giá từ hãng vận chuyển.
- **Admin** vào Disputes để xem yêu cầu bị người bán phản đối. Nhập số tiền bằng 0 để bác yêu cầu hoặc nhập số tiền trong giới hạn đơn để duyệt hoàn. Hệ thống lưu phán quyết. Chưa kết nối tài khoản ngân hàng hay cổng hoàn tiền.
- **Super Admin** vào Settings & permissions để gán một nhóm cho tài khoản đã đăng ký. Tài khoản cần đăng nhập lại khi được cấp vai trò Admin lần đầu. Việc thu hồi quyền của nhóm có hiệu lực ngay ở API. Tài khoản Admin cũ chưa có nhóm phải được phân quyền trước khi dùng các mục được bảo vệ.
- Các hạn xử lý tự động chỉ áp dụng cho đơn mới có cờ `policy_active`. Đơn chờ xác nhận quá hạn được hủy và hoàn tồn. Yêu cầu trả hàng chờ người bán quá ba ngày được duyệt về mặt nghiệp vụ.

## Phạm vi dữ liệu

Kết quả tạo mới PostgreSQL bằng chuỗi migration có **36 bảng nghiệp vụ**, không tính `__EFMigrationsHistory`. Thiết kế 24 bảng ban đầu thiếu 12 bảng so với lần chạy này. Năm bảng đã được thêm trước đó là `wishlist_items`, `conversations`, `chat_messages`, `flash_sale_campaigns`, `flash_sale_items`. Migration Operations bổ sung bảy bảng `market_settings`, `admin_groups`, `admin_members`, `product_media`, `shop_applications`, `mail_codes`, `login_events` và 18 cột trên các bảng nghiệp vụ cũ. Đây là phần tăng thêm so với mã nguồn trước lần chỉnh sửa này. Những migration trước đã mở rộng thiết kế ban đầu.

## Kết quả kiểm thử ngày 17/12/2026

Build Release thành công với 0 lỗi và 0 cảnh báo. EF Core báo không có thay đổi mô hình chưa được ghi vào migration. Hai lần chạy kiểm thử trên cụm PostgreSQL tạm đều hoàn tất, sau đó máy chủ tạm đã dừng.

| Bài kiểm thử | Kết quả đã xác nhận |
|---|---|
| test_step3.py và review_totals.sql | Duyệt hồ sơ, phân quyền, tách đơn, hủy đồng thời, tính lại điểm và ghi nhật ký |
| test_chat.py và test_wishlist.py | Chat hai chiều, quyền xem hội thoại, gợi ý từ khóa và danh sách yêu thích |
| test_web.py | Form đăng nhập, trang theo vai trò, báo cáo và cấu trúc XLSX của Seller và Admin |
| test_flash_sales.py và test_account.py | Giới hạn Flash Sale, cập nhật hồ sơ và quản lý địa chỉ |
| test_operations.py | Thu hồi quyền khi phiên còn hoạt động, chặn danh mục vòng lặp, voucher hết lượt, cấm sửa đánh giá lần hai, khiếu nại và phán quyết cuối cùng, đăng ký lại sau từ chối, khóa đăng nhập, ảnh sản phẩm và lọc thương hiệu |
| test_deadlines.py | Tạo ba đơn trên cơ sở dữ liệu tạm và lùi thời gian để kiểm tra tự hủy, cộng đúng một điểm phạt, tự hoàn thành và tự duyệt hoàn tiền khi quá hạn |
| test_visual_threshold.py | Dùng dữ liệu phản hồi AI giả lập trong kiểm thử để xác minh ngưỡng, cache, kết quả rỗng và hiển thị nhiều vật thể. Không đánh giá độ chính xác của mô hình nhận diện. |

## Triển khai và kiểm thử

Trên Render, API tự chạy 20261218090000_SocialLogins khi chỉ còn migration này hoặc khi còn cả 20261217090000_Operations và 20261218090000_SocialLogins theo thứ tự. Dịch vụ dừng khởi động khi còn migration khác chưa áp dụng. Kiểm tra phiên bản bằng /health/live và phiên bản API qua /health/ready của web. Hồ sơ shop dùng khóa ShopDocuments__Key (32 byte ngẫu nhiên mã hóa Base64), mặc định dẫn xuất từ Jwt__Key. Giữ ổn định khóa đã dùng để mã hóa hồ sơ, chuyển đổi dữ liệu trước khi thay khóa. Cần giữ ổn định cấu hình JWT trước khi tiếp nhận hồ sơ thật. Không ghi mật khẩu hoặc dữ liệu CCCD vào mã nguồn. Dịch vụ email sử dụng Smtp__Host, Smtp__Port, Smtp__From, Smtp__User và Smtp__Password. Khi chưa có SMTP, bản ngoài Development chặn đăng ký mới bằng mật khẩu. Mã vận đơn được nhập thủ công. Quyết định hoàn tiền chưa chuyển tiền.

Lệnh kiểm thử ở thư mục Marketplace

```powershell
dotnet build Marketplace.sln -c Release -m:1 -p:UseSharedCompilation=false
python tests/run_postgres.py --chat --deadlines
python tests/run_postgres.py --threshold
```
