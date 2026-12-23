# Thanh toán VNPAY Sandbox

Cấu hình các biến môi trường sau trên **Marketplace.WebAPI**. Không lưu khóa vào Git hoặc WebClient.

| Biến | Giá trị |
| --- | --- |
| VnPay__TmnCode | Mã website 8 ký tự do VNPAY Sandbox cấp |
| VnPay__HashSecret | Khóa bí mật tương ứng của Sandbox |
| VnPay__ReturnUrl | https://marketplace-web-9bzh.onrender.com/payments/vnpay/return |

Đăng ký IPN với VNPAY cho cùng mã website tại https://marketplace-web-9bzh.onrender.com/payments/vnpay/ipn. Khi dùng tên miền khác, thay tên miền trong cả hai URL bằng địa chỉ HTTPS công khai của WebClient. Khởi động lại API và cập nhật cả WebClient. Không cần migration mới.

## Demo

1. Đăng nhập Buyer, thêm sản phẩm từ 5.000 VND, vào Cart, nhập địa chỉ và chọn VNPAY (Sandbox).
2. Bấm Continue to VNPAY. Dùng dữ liệu thử do VNPAY cung cấp. Không dùng thẻ thật.
3. Mở My orders. Khi IPN hợp lệ báo thành công, trạng thái thanh toán chuyển thành Paid và người bán có thể xác nhận đơn. Nếu quay về trước IPN, tải lại trang sau vài giây.
4. Nếu IPN báo thất bại, hệ thống hủy cả nhóm đơn và trả lại tồn kho, hạn mức flash sale và lượt voucher. Liên kết có hiệu lực 15 phút. Tác vụ nền hủy đơn chưa nhận IPN sau khoảng 30 phút tính từ lúc đặt. Hàng đã đặt không tự thêm lại vào giỏ.

Nếu khách đã thanh toán nhưng trạng thái vẫn chưa cập nhật, kiểm tra IPN và đối soát mã giao dịch trên Sandbox trước khi đặt lại. Giao dịch thành công đến sau khi đơn hết hạn cần đối soát thủ công. Chưa tích hợp hoàn tiền tự động hoặc môi trường giao dịch thật.

## Kiểm thử cục bộ

Chạy trong thư mục Marketplace với .NET 8, Python và PostgreSQL 17. Đặt PG_BIN nếu PostgreSQL nằm ngoài thư mục mặc định.

    dotnet build Marketplace.sln -c Release -m:1
    python tests/run_postgres.py --vnpay

Bộ kiểm thử dùng cơ sở dữ liệu tạm, khóa ngẫu nhiên và IPN mô phỏng. Không gửi giao dịch đến ngân hàng.
