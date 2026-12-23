using System;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ServiceRequestTracker.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddRequestCategories : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "request_categories",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    Name = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Description = table.Column<string>(type: "varchar(500)", maxLength: 500, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    IsActive = table.Column<bool>(type: "tinyint(1)", nullable: false, defaultValue: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_request_categories", x => x.Id);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_request_categories_IsActive",
                table: "request_categories",
                column: "IsActive");

            migrationBuilder.CreateIndex(
                name: "IX_request_categories_Name",
                table: "request_categories",
                column: "Name",
                unique: true);

            // Seed default categories before backfilling existing service requests.
            migrationBuilder.Sql(@"
                INSERT INTO `request_categories` (`Name`, `Description`, `IsActive`, `CreatedAt`, `UpdatedAt`) VALUES
                ('Hardware', 'Laptop, monitor, keyboard, mouse, and other hardware issues.', 1, UTC_TIMESTAMP(6), UTC_TIMESTAMP(6)),
                ('Software', 'Application installations, licenses, crashes, and software updates.', 1, UTC_TIMESTAMP(6), UTC_TIMESTAMP(6)),
                ('Network', 'Wi-Fi connectivity, VPN access, and office network issues.', 1, UTC_TIMESTAMP(6), UTC_TIMESTAMP(6)),
                ('Access and Permissions', 'System access requests, folder permissions, and account privileges.', 1, UTC_TIMESTAMP(6), UTC_TIMESTAMP(6)),
                ('Email and Communication', 'Email client setup, shared mailboxes, and collaboration tools.', 1, UTC_TIMESTAMP(6), UTC_TIMESTAMP(6)),
                ('Other', 'General internal service requests that do not fit other categories.', 1, UTC_TIMESTAMP(6), UTC_TIMESTAMP(6));
            ");

            // Add nullable first so existing rows can be backfilled safely without violating the FK.
            migrationBuilder.AddColumn<int>(
                name: "CategoryId",
                table: "service_requests",
                type: "int",
                nullable: true);

            migrationBuilder.Sql(@"
                UPDATE `service_requests`
                SET `CategoryId` = (SELECT `Id` FROM `request_categories` WHERE `Name` = 'Other' LIMIT 1)
                WHERE `CategoryId` IS NULL;
            ");

            migrationBuilder.AlterColumn<int>(
                name: "CategoryId",
                table: "service_requests",
                type: "int",
                nullable: false,
                oldClrType: typeof(int),
                oldType: "int",
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_service_requests_CategoryId",
                table: "service_requests",
                column: "CategoryId");

            migrationBuilder.AddForeignKey(
                name: "FK_service_requests_request_categories_CategoryId",
                table: "service_requests",
                column: "CategoryId",
                principalTable: "request_categories",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_service_requests_request_categories_CategoryId",
                table: "service_requests");

            migrationBuilder.DropTable(
                name: "request_categories");

            migrationBuilder.DropIndex(
                name: "IX_service_requests_CategoryId",
                table: "service_requests");

            migrationBuilder.DropColumn(
                name: "CategoryId",
                table: "service_requests");
        }
    }
}
