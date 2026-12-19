using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Marketplace.Infrastructure.Migrations;

[DbContext(typeof(AppDbContext))]
[Migration("20261219090000_AdminAccess")]
public sealed class AdminAccess : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        ALTER TABLE admin_members ALTER COLUMN group_name DROP NOT NULL,
            ADD COLUMN grants text[],
            ADD CONSTRAINT admin_access_source CHECK (num_nonnulls(group_name, grants) = 1);
        CREATE VIEW admin_permissions AS
            SELECT m.user_id, m.group_name, COALESCE(m.grants, g.grants) AS grants
            FROM admin_members m LEFT JOIN admin_groups g ON g.name=m.group_name
            JOIN user_roles ur ON ur.user_id=m.user_id
            JOIN roles r ON r.id=ur.role_id AND r.name='ADMIN';
        """);

    protected override void Down(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        DROP VIEW admin_permissions;
        INSERT INTO admin_groups(name, grants)
            SELECT 'Personal ' || user_id, grants FROM admin_members WHERE group_name IS NULL;
        ALTER TABLE admin_members DROP CONSTRAINT admin_access_source;
        UPDATE admin_members SET group_name='Personal ' || user_id WHERE group_name IS NULL;
        ALTER TABLE admin_members ALTER COLUMN group_name SET NOT NULL, DROP COLUMN grants;
        """);
}
