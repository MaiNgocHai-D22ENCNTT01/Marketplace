using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Marketplace.Infrastructure.Migrations;

[DbContext(typeof(AppDbContext))]
[Migration("20261218090000_SocialLogins")]
public sealed class SocialLogins : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        CREATE TABLE social_logins (
            provider text NOT NULL,
            subject text NOT NULL,
            user_id uuid NOT NULL REFERENCES users(id) ON DELETE CASCADE,
            linked_at timestamptz NOT NULL DEFAULT now(),
            PRIMARY KEY(provider, subject),
            UNIQUE(user_id, provider)
        );
        """);

    protected override void Down(MigrationBuilder migrationBuilder) =>
        migrationBuilder.Sql("DROP TABLE social_logins");
}
