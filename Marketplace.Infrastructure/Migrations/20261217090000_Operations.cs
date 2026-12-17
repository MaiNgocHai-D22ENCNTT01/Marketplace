using Microsoft.EntityFrameworkCore.Migrations;

namespace Marketplace.Infrastructure.Migrations;

public sealed partial class Operations : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        CREATE TABLE market_settings (
            singleton boolean PRIMARY KEY DEFAULT true CHECK(singleton),
            fee numeric(5,2) NOT NULL DEFAULT 3 CHECK(fee BETWEEN 0 AND 100),
            return_days int NOT NULL DEFAULT 7 CHECK(return_days BETWEEN 1 AND 90),
            confirm_days int NOT NULL DEFAULT 3 CHECK(confirm_days BETWEEN 1 AND 30));
        INSERT INTO market_settings DEFAULT VALUES;
        ALTER TABLE orders ADD COLUMN fee_rate numeric(5,2) NOT NULL DEFAULT 0,
            ADD COLUMN return_days int NOT NULL DEFAULT 7, ADD COLUMN confirm_days int NOT NULL DEFAULT 3,
            ADD COLUMN delivered_at timestamptz, ADD COLUMN tracking text, ADD COLUMN cancel_reason text;
        ALTER TABLE shops ADD COLUMN renamed_at timestamptz, ADD COLUMN banner text;
        ALTER TABLE categories ADD COLUMN required_attributes text NOT NULL DEFAULT '';
        ALTER TABLE users ADD COLUMN failed_logins int NOT NULL DEFAULT 0, ADD COLUMN locked_until timestamptz;
        CREATE TABLE admin_groups (name text PRIMARY KEY, grants text[] NOT NULL);
        CREATE TABLE admin_members (user_id uuid PRIMARY KEY REFERENCES users(id), group_name text NOT NULL REFERENCES admin_groups(name));
        ALTER TABLE orders ADD COLUMN policy_active boolean NOT NULL DEFAULT false, ADD COLUMN receipt_days int NOT NULL DEFAULT 3;
        ALTER TABLE market_settings ADD COLUMN receipt_days int NOT NULL DEFAULT 3 CHECK(receipt_days BETWEEN 1 AND 30);
        ALTER TABLE reviews ADD COLUMN edited boolean NOT NULL DEFAULT false;
        ALTER TABLE shops ADD COLUMN penalties int NOT NULL DEFAULT 0;
        CREATE TABLE product_media (id uuid PRIMARY KEY, shop_id uuid NOT NULL REFERENCES shops(id), content bytea NOT NULL, mime text NOT NULL);
        CREATE TABLE shop_applications (shop_id uuid PRIMARY KEY REFERENCES shops(id), fingerprint text NOT NULL, payload text NOT NULL);
        ALTER TABLE users ADD COLUMN avatar text, ADD COLUMN birth_date date, ADD COLUMN gender text;
        CREATE TABLE mail_codes (email text, purpose text, digest text NOT NULL, issued timestamptz DEFAULT now(),
            attempts int NOT NULL DEFAULT 0, PRIMARY KEY(email,purpose));
        CREATE TABLE login_events (user_id uuid REFERENCES users(id), logged_at timestamptz DEFAULT now(), device text);
        CREATE INDEX login_events_user ON login_events(user_id,logged_at DESC);
        CREATE UNIQUE INDEX one_active_return ON return_refund_requests(order_id) WHERE status IN ('PENDING','DISPUTED');
        """);

    protected override void Down(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        DROP INDEX one_active_return;
        ALTER TABLE users DROP COLUMN avatar,DROP COLUMN birth_date,DROP COLUMN gender;
        ALTER TABLE orders DROP COLUMN policy_active,DROP COLUMN receipt_days;
        ALTER TABLE reviews DROP COLUMN edited;
        ALTER TABLE shops DROP COLUMN penalties;
        DROP TABLE product_media,shop_applications,mail_codes,admin_members,admin_groups,login_events,market_settings;
        ALTER TABLE users DROP COLUMN failed_logins, DROP COLUMN locked_until;
        ALTER TABLE categories DROP COLUMN required_attributes;
        ALTER TABLE shops DROP COLUMN renamed_at, DROP COLUMN banner;
        ALTER TABLE orders DROP COLUMN fee_rate, DROP COLUMN return_days, DROP COLUMN confirm_days,
            DROP COLUMN delivered_at, DROP COLUMN tracking, DROP COLUMN cancel_reason;
        """);
}
