-- Demo inbox only. Never append to an existing customer/shop conversation.
WITH examples(customer_id, email, topic, age, preferred) AS (
    VALUES
        ('f5e4b8e0-6f31-61be-5cac-e159c04f9d52'::uuid, 'review-0@example.invalid', 'size', interval '6 minutes', 'Girl Summer Dress'),
        ('65920468-080c-7470-6e74-2d97143f18bd'::uuid, 'review-1@example.invalid', 'color', interval '42 minutes', 'Gray Dress'),
        ('5f1a4d0a-00c3-3ae0-1499-7572e246433d'::uuid, 'review-2@example.invalid', 'exchange', interval '3 hours', 'Blue Frock')
), participants AS (
    SELECT e.*, s.id AS shop_id, s.user_id AS seller_id,
        (SELECT p.id FROM products p
         JOIN categories c ON c.id = p.category_id AND c.status = 'ACTIVE'
         WHERE p.shop_id = s.id AND p.status = 'ACTIVE'
           AND (p.name = e.preferred OR EXISTS (
               SELECT 1 FROM product_variants v WHERE v.product_id = p.id
                 AND v.status = 'ACTIVE' AND v.sku IN ('DEMO-POLO-SAND','DEMO-TEE-MINT')))
         ORDER BY (p.name = e.preferred) DESC, p.id LIMIT 1) AS product_id
    FROM examples e
    JOIN users buyer ON buyer.id = e.customer_id AND buyer.email = e.email AND buyer.status = 'ACTIVE'
    JOIN shops s ON s.id = 'e56d5d27-3b8b-ea2a-b1b2-e1f30e12fcc6' AND s.status = 'ACTIVE'
    JOIN users seller ON seller.id = s.user_id AND seller.id = '34a85cba-0243-17cf-a5ab-78b94cf44474'
        AND seller.email = 'seller@example.invalid' AND seller.status = 'ACTIVE'
), threads AS (
    INSERT INTO conversations(id, customer_id, shop_id, last_message_at)
    SELECT gen_random_uuid(), customer_id, shop_id, now() - age FROM participants
    ON CONFLICT (customer_id, shop_id) DO NOTHING
    RETURNING id, customer_id, last_message_at
), dialogue(topic, minutes_before_last, from_shop, body) AS (
    VALUES
        ('size', 9, false, 'Hi! I am between two sizes. Could you help me pick one?'),
        ('size', 6, true, 'Of course! What is your chest measurement, and do you prefer a relaxed or fitted look?'),
        ('size', 0, false, 'My chest measures 88 cm. I prefer a relaxed fit. Would you recommend M or L?'),
        ('color', 0, false, 'Hi! Is this color the same in daylight as it looks in the photos?'),
        ('exchange', 15, false, 'I am buying this as a gift. What should I do if it does not fit?'),
        ('exchange', 11, true, 'Please keep the tags attached and check the return options under My orders before confirming receipt.'),
        ('exchange', 4, false, 'Can I message you here if I need help with the return?'),
        ('exchange', 0, true, 'Absolutely! Just send us the order number here and we will walk you through it.')
)
INSERT INTO chat_messages(id, conversation_id, sender_id, content, product_id, is_read, created_at)
SELECT gen_random_uuid(), t.id, CASE WHEN d.from_shop THEN p.seller_id ELSE p.customer_id END,
       d.body, CASE WHEN d.minutes_before_last = max(d.minutes_before_last) OVER (PARTITION BY t.id)
                    THEN p.product_id END,
       d.from_shop OR d.minutes_before_last > 0,
       t.last_message_at - d.minutes_before_last * interval '1 minute'
FROM threads t JOIN participants p USING (customer_id) JOIN dialogue d USING (topic);
