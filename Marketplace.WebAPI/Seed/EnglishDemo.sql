-- Executed under the demo seeder's transaction lock. Match original values
-- and seed identities so reruns preserve edits, prices and inventory.
CREATE TEMP TABLE demo_names ON COMMIT DROP AS SELECT * FROM (VALUES
    ('34a85cba-0243-17cf-a5ab-78b94cf44474', 'Studio Vải', 'Fabric Studio'),
    ('da43ed4f-6e98-ffe0-a513-be129662b652', 'Tiệm Phố', 'City Store'),
    ('954e8ef1-0c2f-04ec-7115-fd61a05930c0', 'Góc Công Nghệ', 'Tech Corner'),
    ('f33f5567-dc80-a609-4a3e-64f494b2dde2', 'Nhà Mộc', 'Oak House'),
    ('52459830-db3e-79ea-d408-3ef075e56b58', 'Góc Giấy', 'Paper Corner'),
    ('2a314fff-b6c4-3f91-dab2-7e2211b71361', 'Nhịp Sống', 'Active Life'),
    ('a44c6b06-d927-9ade-578d-b8a482cae08a', 'Khách hàng mẫu', 'Demo Customer'),
    ('16a8e3d4-66e2-279f-948d-197d47020a90', 'Quản trị viên mẫu', 'Demo Administrator'),
    ('f5e4b8e0-6f31-61be-5cac-e159c04f9d52', 'Minh Anh', 'Alex Morgan'),
    ('65920468-080c-7470-6e74-2d97143f18bd', 'Quốc Bảo', 'James Miller'),
    ('5f1a4d0a-00c3-3ae0-1499-7572e246433d', 'Thu Hà', 'Emma Davis'),
    ('ddeca4e2-b2e4-acd6-c832-0edf103b3b3d', 'Bảo Ngọc', 'Amy Taylor'),
    ('a673bd15-db47-69d9-0105-782cc4a3506f', 'Đức Minh', 'Ben Clark'),
    ('8ada714f-c4c7-5208-82e3-538bbcf23f12', 'Khách mô phỏng 1', 'Demo customer 1'),
    ('fe96b519-f22c-50cf-afc5-86925d872abb', 'Khách mô phỏng 2', 'Demo customer 2'),
    ('d0ad06d4-bdf6-5127-9dce-128e93dc1c1c', 'Khách mô phỏng 3', 'Demo customer 3')
) AS t(id, original, english);
CREATE TEMP TABLE demo_shops ON COMMIT DROP AS SELECT * FROM (VALUES
    ('e56d5d27-3b8b-ea2a-b1b2-e1f30e12fcc6', 'Studio Vải', 'Fabric Studio'),
    ('403238ed-3663-b9e4-68b6-129212c3a15a', 'Tiệm Phố', 'City Store'),
    ('a6b18170-b25e-94fd-4049-893b3904d000', 'Góc Công Nghệ', 'Tech Corner'),
    ('6664cf60-e27d-199a-99fd-5a5d4e56b063', 'Nhà Mộc', 'Oak House'),
    ('8c7bd21e-d699-0bcd-2ba5-9584143de481', 'Góc Giấy', 'Paper Corner'),
    ('3f02a4d8-2dac-26da-b613-f4788d3feb5e', 'Nhịp Sống', 'Active Life')
) AS t(id, original, english);
CREATE TEMP TABLE demo_categories ON COMMIT DROP AS SELECT * FROM (VALUES
    ('6358a595-3660-3eb2-8fee-08d67a79177c', 'Thời trang', 'Fashion'),
    ('85c1b14d-2fe3-5539-f2e1-3478f65e89de', 'Phụ kiện', 'Accessories'),
    ('64fb02dd-e3d0-65c2-735c-a6bd60d9cb72', 'Điện tử', 'Electronics'),
    ('9785bda1-e3b9-0d5d-c64b-b5a3622dd43a', 'Gia dụng', 'Home & Living'),
    ('ba9676e1-7956-9986-0bc3-cbc21adeb8cf', 'Văn phòng phẩm', 'Stationery'),
    ('5b01d779-9d86-2bb4-2fdb-3fb5b014a35b', 'Thể thao', 'Sports'),
    ('5a4b51d0-7cf8-51fa-bc72-7abdb6e286de', 'Điện thoại & Máy tính bảng', 'Phones & Tablets'),
    ('751a64e3-852d-595e-8dcf-6f2c01f6b5d7', 'Thời trang Nam', 'Men''s Clothing'),
    ('583d0c08-1d91-5df2-998b-5a5c58ff440c', 'Giày dép & Phụ kiện', 'Footwear & Accessories'),
    ('134d6254-e200-59c4-8b49-e875c0ecc1fd', 'Thời trang Nữ', 'Women''s Clothing'),
    ('6f8e78e6-df4a-5e17-b71c-fa66780b864c', 'Mỹ phẩm', 'Beauty'),
    ('a3c7aea5-703f-5815-9814-006ac679a5e7', 'Nước hoa', 'Fragrances'),
    ('5cf86f30-ac83-5999-b3d7-508083989b35', 'Nội thất', 'Furniture'),
    ('c4b8602d-8419-50e3-aa98-e2fc1494a104', 'Đồ gia dụng', 'Home Essentials'),
    ('16ec0ef3-862a-5e92-acd6-b026dc82be43', 'Phụ kiện điện thoại', 'Phone Accessories'),
    ('05e70eb7-8a6b-5772-98de-8f2ec6fa5c35', 'Đồng hồ', 'Watches'),
    ('35cea9a1-159d-5447-abea-bb2fae385302', 'Túi xách', 'Handbags'),
    ('1c95368c-0f02-56f3-8f0c-311db3aa3812', 'Trang sức', 'Jewelry'),
    ('a4db65ed-b36d-5301-8045-226c7b0b35a3', 'Kính mắt', 'Eyewear'),
    ('9fe3c947-9244-5411-92a7-125a8b929d01', 'Thể thao & Dã ngoại', 'Sports & Outdoors'),
    ('9b50bbf7-0c99-54af-ad0b-112e610bb11c', 'Thực phẩm', 'Groceries'),
    ('a5246686-d4ea-58ec-b410-b2e1958409f9', 'Xe máy', 'Motorcycles'),
    ('3875945c-c54d-5253-9100-502653bcb4c1', 'Ô tô', 'Cars')
) AS t(id, original, english);
UPDATE users u SET full_name=t.english FROM demo_names t WHERE u.id=t.id::uuid AND u.full_name=t.original;
-- Imports can reuse existing IDs. Only match alternate IDs with a fixture SKU.
CREATE TEMP TABLE imported_catalog ON COMMIT DROP AS
SELECT DISTINCT p.shop_id, p.category_id FROM products p
JOIN product_variants v ON v.product_id=p.id WHERE v.sku LIKE 'REAL-DJ-%';
UPDATE shops s SET name=t.english FROM demo_shops t WHERE s.name=t.original
AND (s.id=t.id::uuid OR EXISTS (SELECT 1 FROM imported_catalog i WHERE i.shop_id=s.id));
UPDATE categories c SET name=t.english FROM demo_categories t WHERE c.name=t.original
AND (c.id=t.id::uuid OR EXISTS (SELECT 1 FROM imported_catalog i WHERE i.category_id=c.id));

CREATE TEMP TABLE demo_products ON COMMIT DROP AS
SELECT v.product_id, v.id AS variant_id, v.sku, c.original AS old_color, c.english AS new_color,
       p.original || ' – ' || c.original AS old_name, p.english || ' – ' || c.english AS new_name,
       p.original || ', màu ' || lower(c.original) || ', thuộc bộ sưu tập của ' || p.shop || '.' AS old_description,
       p.english || ' in ' || lower(c.english) || ' from ' || p.new_shop || '.' AS new_description
FROM (VALUES
    ('TEE', 'Áo thun cổ tròn', 'Crew Neck T-Shirt', 'Studio Vải', 'Fabric Studio'),
    ('POLO', 'Áo polo cổ bẻ', 'Classic Polo Shirt', 'Studio Vải', 'Fabric Studio'),
    ('TOTE', 'Túi tote canvas', 'Canvas Tote Bag', 'Tiệm Phố', 'City Store'),
    ('PACK', 'Balo đi học', 'School Backpack', 'Tiệm Phố', 'City Store'),
    ('MOUSE', 'Chuột không dây', 'Wireless Mouse', 'Góc Công Nghệ', 'Tech Corner'),
    ('AUDIO', 'Tai nghe chụp tai', 'Over-Ear Headphones', 'Góc Công Nghệ', 'Tech Corner'),
    ('CUP', 'Ly gốm 350 ml', '350 ml Ceramic Mug', 'Nhà Mộc', 'Oak House'),
    ('BOTTLE', 'Bình nước 600 ml', '600 ml Water Bottle', 'Nhà Mộc', 'Oak House'),
    ('BOOK', 'Sổ tay A5', 'A5 Notebook', 'Góc Giấy', 'Paper Corner'),
    ('BINDER', 'Bìa còng A4', 'A4 Ring Binder', 'Góc Giấy', 'Paper Corner'),
    ('WEIGHT', 'Tạ tay 2 kg', '2 kg Dumbbell', 'Nhịp Sống', 'Active Life'),
    ('MAT', 'Thảm yoga 6 mm', '6 mm Yoga Mat', 'Nhịp Sống', 'Active Life')
) AS p(code, original, english, shop, new_shop)
CROSS JOIN (VALUES
    ('MINT', 'Xanh bạc hà', 'Mint'),
    ('NAVY', 'Xanh navy', 'Navy'),
    ('CORAL', 'San hô', 'Coral'),
    ('SAND', 'Be cát', 'Sand'),
    ('PLUM', 'Tím mận', 'Plum'),
    ('OLIVE', 'Xanh ô liu', 'Olive'),
    ('SKY', 'Xanh da trời', 'Sky Blue'),
    ('OCHRE', 'Vàng đất', 'Ochre'),
    ('ROSE', 'Hồng phấn', 'Rose'),
    ('SLATE', 'Xám đá', 'Slate')
) AS c(code, original, english)
JOIN product_variants v ON v.sku='DEMO-' || p.code || '-' || c.code;
UPDATE products p SET name=t.new_name FROM demo_products t WHERE p.id=t.product_id AND p.name=t.old_name;
UPDATE products p SET description=t.new_description FROM demo_products t
WHERE p.id=t.product_id AND p.description=t.old_description;
UPDATE product_variants v SET attributes=json_build_object('color',t.new_color)
FROM demo_products t WHERE v.id=t.variant_id AND v.attributes::jsonb=jsonb_build_object('color',t.old_color);
UPDATE flash_sale_campaigns c SET title='Three-hour flash sale' WHERE title='Flash Sale trong 3 giờ'
AND EXISTS (SELECT 1 FROM flash_sale_items i JOIN demo_products t ON i.variant_id=t.variant_id WHERE i.campaign_id=c.id);

UPDATE reviews r SET comment=t.english FROM (VALUES
    ('99ba35ed-d9ec-ebf9-31ac-dc04f66930a8', 'Vải mềm, mặc vừa vai.', 'Soft fabric and a good fit across the shoulders.'),
    ('0a96386d-b54c-4c1b-974a-564f369ba5f7', 'Màu ngoài đời nhạt hơn ảnh một chút.', 'The color is slightly lighter than it looks online.'),
    ('8e4e29af-0a40-695d-0c0a-33409e9c1f6e', 'Đường may ở cổ áo rất gọn.', 'The stitching around the collar is neat.'),
    ('75cbdec3-7a57-d7c5-9482-197a3a10c2af', 'Hàng giao nhanh, áo được gấp gọn. Mình mặc đi làm cả ngày vẫn thấy mát, màu xanh đúng như hình.', 'Arrived quickly and neatly folded. It kept me cool all day at work and the color matches the photo.'),
    ('316c8dff-6376-e33e-53f2-98c8295bc8e5', 'Mình cao 1m65, chọn theo bảng kích thước thì vừa. Giặt một lần cổ áo vẫn giữ dáng.', 'I am 165 cm tall and the size chart was accurate. The collar kept its shape after washing.'),
    ('668561ea-3783-3c75-4372-0a9f08f6cfc3', 'Túi vừa sách khổ A4.', 'Fits A4 books.'),
    ('9255c76f-6cbd-4d16-0a9c-78ec94c829ed', 'Quai túi chắc, đeo không cấn vai.', 'The straps feel sturdy and comfortable.'),
    ('54dbebcd-22bf-7f1d-078b-030d9190bf80', 'Mình muốn có thêm một ngăn nhỏ bên trong.', 'I wish it had a small inside pocket.'),
    ('304534d7-d69f-d64f-55ab-030993267392', 'Quai đủ dài để đeo vai kể cả khi mặc áo khoác. Mình đựng hai quyển sách và một chai nước vẫn thoải mái.', 'The straps fit over my winter coat. There is room for two books and a water bottle.'),
    ('1873a68b-e926-dfce-cc5d-efffa441f08f', 'Đáy túi hơi mềm nên khi để nhiều đồ sẽ võng một chút. Bù lại đường chỉ rất đều.', 'The bottom sags a little under heavy loads, but the stitching is very even.'),
    ('b6d7cf2f-e601-9a29-9531-e3536fa52026', 'Chuột kết nối nhanh với laptop.', 'Paired quickly with my laptop.'),
    ('b9e0052b-ed79-e52e-2f9d-620f4b3965c1', 'Nút cuộn hơi cứng với mình.', 'The scroll wheel feels a bit stiff.'),
    ('5d2bb83b-a9c5-8069-d8d5-713eb59842f6', 'Cầm vừa tay, bấm khá êm.', 'Comfortable grip and quiet clicks.'),
    ('db1c5fde-c358-3a3a-4bd1-984120f74fee', 'Đầu thu nằm trong ngăn pin nên lúc mở hộp mình tìm một lúc mới thấy. Cắm vào máy là dùng được ngay.', 'It took me a minute to find the receiver inside the battery compartment. It worked as soon as I plugged it in.'),
    ('834ec215-5843-9e96-5e3b-a9944fba1cca', 'Dùng trong phòng làm việc yên tĩnh thì tiếng bấm vẫn nghe nhẹ. Di chuột trên bàn gỗ rất mượt.', 'I can hear a faint click in a quiet office. It glides smoothly on my wooden desk.'),
    ('f3d0952e-8980-7e71-124e-be5d4bd1bad1', 'Men gốm mịn, màu đẹp.', 'Beautiful color and a smooth glaze.'),
    ('f2c02c01-a0f1-c9e2-b80c-8174ff57cd28', 'Ly vừa đủ cho một phần cà phê sáng.', 'Just the right size for my morning coffee.'),
    ('a7d1c7b1-9df9-0cdd-7f5c-606bb49a565d', 'Shop bọc kỹ nên ly đến nơi còn nguyên.', 'The shop packed it well and it arrived intact.'),
    ('65f4a024-341f-6690-2735-36daf6255edd', 'Ly được chèn giấy kín hộp, mở ra không bị sứt miệng. Màu men dưới ánh nắng nhìn rất đẹp.', 'The paper padding protected the rim from chips. The glaze looks lovely in sunlight.'),
    ('468e2bc1-40ba-0228-5219-19aa52b6d36a', 'Mình dùng pha latte mỗi sáng. Quai vừa hai ngón tay, phần đáy đặt trên bàn khá vững.', 'I use it for my morning latte. The handle fits two fingers and the base feels steady.'),
    ('7a120bf6-dede-edf9-fdbf-a18b8b7cd20c', 'Giấy viết bút mực không bị lem.', 'Ink dries without smudging.'),
    ('c1fe13a8-1e59-089e-bf17-27143d4bb430', 'Khổ A5 bỏ vừa túi đi học.', 'The A5 size fits in my school bag.'),
    ('c990bec7-4159-a239-211e-6b2292b9ea32', 'Bìa đẹp, mình muốn giấy dày hơn chút.', 'Nice cover. I wish the paper were a little thicker.'),
    ('b772bec3-2994-20aa-6942-5c9d1614d65d', 'Mình viết bút gel cả hai mặt, mực không thấm sang trang sau. Khổ sổ vừa với túi đi học.', 'I can write on both sides with a gel pen without the ink bleeding through. It fits in my school bag.'),
    ('25a986df-8541-f06a-87d6-e03ea0e37d60', 'Gáy sổ lúc mới mở hơi cứng, dùng vài hôm thì dễ lật hơn. Giấy màu dịu, đọc lâu không chói.', 'The binding was stiff at first but loosened up after a few days. The paper is easy on the eyes.'),
    ('f82721a5-fa3a-cea9-abdb-e875338c96f1', 'Tay cầm bám tốt khi tập.', 'Good grip during workouts.'),
    ('270dc45f-45ed-9599-0781-302d3dfe999f', 'Tạ khá gọn, dễ cất.', 'Compact and easy to store.'),
    ('f635a507-d327-351f-da2c-1a61e2190a3a', 'Đúng mức cân và màu mình chọn.', 'Exactly the weight and color I ordered.'),
    ('f34dd3e0-ed0f-1fa4-238d-87e2412be40f', 'Tạ bọc kỹ, nhận đủ hai chiếc mình đã đặt. Lớp phủ cầm chắc tay kể cả khi lòng bàn tay hơi ướt.', 'Both weights arrived securely wrapped. The coating gives me a good grip even with sweaty hands.'),
    ('2a20edbc-0225-9ed3-5321-6a2290560b11', 'Mình dùng tập vai ở nhà, trọng lượng vừa sức. Đặt xuống sàn gỗ nhẹ nhàng nên ít gây tiếng động.', 'I use it for shoulder exercises at home. It is quiet when I set it down gently on the wooden floor.')
) AS t(id,original,english) WHERE r.id=t.id::uuid AND r.comment=t.original;
UPDATE reviews r SET seller_reply='Thanks for sharing your experience with ' || t.english || '!'
FROM demo_shops t JOIN products p ON p.shop_id=t.id::uuid JOIN users u ON u.email LIKE 'review-%@example.invalid'
WHERE r.product_id=p.id AND r.customer_id=u.id AND r.seller_reply='Cảm ơn bạn đã chia sẻ trải nghiệm với ' || t.original || '!';

-- Only synthetic orders may have their snapshots translated.
UPDATE orders o SET shipping_address_snapshot=json_build_object('RecipientName',t.english,'Phone','0900000000','DetailAddress','123 Example Street')
FROM order_groups g JOIN demo_names t ON g.customer_id=t.id::uuid
WHERE o.order_group_id=g.id AND o.shipping_address_snapshot::jsonb=jsonb_build_object('RecipientName',t.original,'Phone','0900000000','DetailAddress','Địa chỉ minh họa');
UPDATE order_items i SET product_name_snapshot=t.new_name,
    variant_snapshot=json_build_object('sku',t.sku,'attributes',json_build_object('color',t.new_color))
FROM demo_products t, orders o JOIN order_groups g ON o.order_group_id=g.id JOIN users u ON g.customer_id=u.id
WHERE i.order_id=o.id AND u.email LIKE 'review-%@example.invalid' AND i.variant_id=t.variant_id AND i.product_name_snapshot=t.old_name
AND i.variant_snapshot::jsonb=jsonb_build_object('sku',t.sku,'attributes',jsonb_build_object('color',t.old_color));

-- Imported DummyJSON fixtures.
UPDATE products p SET description=t.english || substr(p.description,length(t.original)+1,
    length(p.description)-length(t.original)-length('[DỮ LIỆU MÔ PHỎNG] Nguồn: DummyJSON. Giá quy đổi tham khảo; màu/cỡ, tồn kho và đánh giá là dữ liệu demo.')) ||
    '[DEMO DATA] Source — DummyJSON. Prices are estimates. Options, stock and reviews are simulated.'
FROM demo_categories t WHERE starts_with(p.description,t.original || ' — ')
AND right(p.description,length('[DỮ LIỆU MÔ PHỎNG] Nguồn: DummyJSON. Giá quy đổi tham khảo; màu/cỡ, tồn kho và đánh giá là dữ liệu demo.'))='[DỮ LIỆU MÔ PHỎNG] Nguồn: DummyJSON. Giá quy đổi tham khảo; màu/cỡ, tồn kho và đánh giá là dữ liệu demo.' AND EXISTS
(SELECT 1 FROM product_variants v WHERE v.product_id=p.id AND v.sku LIKE 'REAL-DJ-%');
UPDATE reviews r SET comment=t.english FROM (VALUES
    ('[Đánh giá mô phỏng] Sản phẩm đẹp, đóng gói cẩn thận.', '[Demo review] Looks great and arrived well packaged.'),
    ('[Đánh giá mô phỏng] Hình ảnh rõ ràng, chất lượng phù hợp giá tiền.', '[Demo review] The photos are accurate. Good value for money.'),
    ('[Đánh giá mô phỏng] Mẫu mã ưng ý, dễ sử dụng.', '[Demo review] I like the design and find it easy to use.')
) AS t(original,english), users u WHERE r.customer_id=u.id AND u.email LIKE 'real-import-reviewer-%@example.invalid' AND r.comment=t.original;
CREATE TEMP TABLE demo_options ON COMMIT DROP AS SELECT * FROM (VALUES
    ('{"Màu sắc": "Đen", "Kích cỡ": "M"}', '{"Color": "Black", "Size": "M"}'),
    ('{"Màu sắc": "Đen", "Kích cỡ": "L"}', '{"Color": "Black", "Size": "L"}'),
    ('{"Màu sắc": "Đen", "Kích cỡ": "XL"}', '{"Color": "Black", "Size": "XL"}'),
    ('{"Màu sắc": "Theo ảnh", "Kích cỡ": "38"}', '{"Color": "As pictured", "Size": "38"}'),
    ('{"Màu sắc": "Theo ảnh", "Kích cỡ": "39"}', '{"Color": "As pictured", "Size": "39"}'),
    ('{"Màu sắc": "Theo ảnh", "Kích cỡ": "40"}', '{"Color": "As pictured", "Size": "40"}'),
    ('{"Màu sắc": "Đen"}', '{"Color": "Black"}'),
    ('{"Màu sắc": "Bạc"}', '{"Color": "Silver"}'),
    ('{"Phiên bản": "Tiêu chuẩn"}', '{"Edition": "Standard"}')
) AS t(original,english);
UPDATE product_variants v SET attributes=t.english::json FROM demo_options t
WHERE v.sku LIKE 'REAL-DJ-%' AND v.attributes::jsonb=t.original::jsonb;
UPDATE order_items i SET variant_snapshot=t.english::json FROM demo_options t, orders o
WHERE i.order_id=o.id AND o.shipping_address_snapshot->>'Source'='import_real_data' AND i.variant_snapshot::jsonb=t.original::jsonb;
UPDATE orders SET shipping_address_snapshot=json_build_object('FullName','Demo customer','Phone','0000000000',
    'DetailAddress','DEMO DATA — DO NOT SHIP','Source','import_real_data')
WHERE shipping_address_snapshot::jsonb=jsonb_build_object('FullName','Khách mô phỏng','Phone','0000000000',
    'DetailAddress','DỮ LIỆU MÔ PHỎNG — KHÔNG GIAO HÀNG','Source','import_real_data');
