# Tìm sản phẩm theo từ khóa

## 1. Schema PostgreSQL và dữ liệu mẫu

Ứng dụng dùng các bảng có sẵn trong Marketplace.Infrastructure/Migrations. Không cần migration mới.

| Trường kết quả | Nguồn |
|---|---|
| id, name, price, description | products.id, name, base_price, description |
| category | categories.name qua products.category_id |
| sku | product_variants.sku của biến thể đang hoạt động khớp mã, hoặc biến thể giá thấp nhất |
| brand | attributes JSON của biến thể, khóa Brand hoặc brand. Nếu thiếu, dùng thương hiệu của sản phẩm mẫu DummyJSON theo UUID trong Marketplace.WebAPI/Seed/SearchLabels.json. Có thể null. |
| stock | Tổng stock_quantity của các biến thể ACTIVE |
| thumbnail_url | product_images.image_url, ưu tiên is_primary. URL tương đối tính từ WebAPI. |

Chỉ sản phẩm có trạng thái ACTIVE thuộc shop và danh mục đang hoạt động mới được đưa vào kết quả. Giá lọc và sắp xếp là giá cơ bản của sản phẩm. Mỗi sản phẩm được tính một lần.

- search-sample.sql minh họa cấu trúc kết quả bằng hai bản ghi trong bảng tạm, tự hoàn tác. Dữ liệu chạy thật của môi trường Development do DataSeeder tạo.
- search-indexes.sql chứa các chỉ mục B-tree cho danh mục, giá, ngày và GIN pg_trgm cho biểu thức tìm chuỗi con. Tệp này tùy chọn, cần quyền cài pg_trgm. So sánh EXPLAIN (ANALYZE, BUFFERS) trên dữ liệu đại diện trước khi áp dụng. Truy vấn ngắn, nhiều nhánh OR hoặc bảng nhỏ vẫn có thể quét tuần tự.

## 2. Backend

Trong Marketplace.WebAPI/Controllers, ProductsController.Search.cs lọc và phân trang trên PostgreSQL. ProductsController.Suggestions.cs dùng chung bộ lọc, ưu tiên tên trùng và tên bắt đầu bằng từ khóa. EF Core tham số hóa đầu vào. Các ký tự % và _ được coi là văn bản.

- GET /api/products/search?keyword=ao%20thun&category=Fashion&minPrice=100000&maxPrice=250000&sortBy=price_asc&page=1&limit=12
- GET /api/products/suggestions?q=ao%20thun trả về tối đa 6 gợi ý từ 2 ký tự.
- keyword dài tối đa 256 ký tự, khớp một phần tên, SKU, thương hiệu hoặc danh mục. Một số sản phẩm và danh mục mẫu có thêm tên Việt – Anh. Không sửa lỗi chính tả.
- category nhận tên, slug hoặc UUID. Có thể lọc thêm bằng brand, rating từ 1 đến 5 và categoryId.
- sortBy nhận name (mặc định), price_asc, price_desc, newest hoặc sold. page từ 1 đến 1.000.000, limit từ 1 đến 100, mặc định 24. Giá không âm và minPrice không vượt maxPrice.
- Phản hồi gồm items, total, page, limit, totalPages và categories. Sai tham số trả HTTP 400. Trang vượt phạm vi có items rỗng.
- GET /api/products giữ kiểu mảng cũ nếu không truyền page, limit, category hay sortBy.

## 3. Frontend

Marketplace.WebClient dùng Razor MVC. HomeController tải một trang dữ liệu cho Views/Home/Index.cshtml. wwwroot/js/suggestions.js chờ 350 ms, hủy yêu cầu cũ, hỗ trợ bộ gõ tiếng Việt và điều hướng bằng phím mũi tên, Enter, Escape. Khi tắt JavaScript vẫn có thể gửi biểu mẫu và chuyển trang.

## 4. Chạy thử

Dùng .NET 8 SDK và PostgreSQL với cấu hình ConnectionStrings:Marketplace của WebAPI. Chạy từ thư mục Marketplace.

```powershell
dotnet restore Marketplace.sln
dotnet build Marketplace.sln -c Release
dotnet run --project Marketplace.WebAPI --launch-profile http -- --migrate
dotnet run --project Marketplace.WebAPI --launch-profile http
```

Mở PowerShell thứ hai trong cùng thư mục.

```powershell
dotnet run --project Marketplace.WebClient --launch-profile http
```

Mở http://localhost:5215/?keyword=ao%20thun hoặc http://localhost:5116/api/products/search?keyword=DEMO-MOUSE&page=1&limit=5. Với cơ sở dữ liệu đã cập nhật, bỏ qua bước --migrate. Khi triển khai, cập nhật API trước WebClient.

Kiểm thử tích hợp dùng Python và PostgreSQL 17 cục bộ. Sau khi build Release, chạy `python tests/run_postgres.py`. Bộ kiểm thử tạo và dừng một cụm PostgreSQL riêng.
