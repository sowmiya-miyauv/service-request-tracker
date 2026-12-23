using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ServiceRequestTracker.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddTicketNumbersAndSequences : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ticket_sequences",
                columns: table => new
                {
                    Year = table.Column<int>(type: "int", nullable: false),
                    LastNumber = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ticket_sequences", x => x.Year);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            // Add nullable first so existing rows can be backfilled chronologically before adding UNIQUE + NOT NULL.
            migrationBuilder.AddColumn<string>(
                name: "TicketNumber",
                table: "service_requests",
                type: "varchar(30)",
                maxLength: 30,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            // Backfill missing ticket numbers in CreatedAt ASC, Id ASC order per UTC year,
            // preserving any already-populated valid SR-YYYY-NNNN values.
            migrationBuilder.Sql(@"
                UPDATE `service_requests` sr
                INNER JOIN (
                    SELECT
                        missing.`Id`,
                        YEAR(missing.`CreatedAt`) AS `Yr`,
                        COALESCE(existing.`MaxSeq`, 0) + ROW_NUMBER() OVER (
                            PARTITION BY YEAR(missing.`CreatedAt`)
                            ORDER BY missing.`CreatedAt` ASC, missing.`Id` ASC
                        ) AS `Seq`
                    FROM `service_requests` missing
                    LEFT JOIN (
                        SELECT
                            CAST(SUBSTRING_INDEX(SUBSTRING_INDEX(`TicketNumber`, '-', 2), '-', -1) AS UNSIGNED) AS `Yr`,
                            MAX(CAST(SUBSTRING_INDEX(`TicketNumber`, '-', -1) AS UNSIGNED)) AS `MaxSeq`
                        FROM `service_requests`
                        WHERE `TicketNumber` REGEXP '^SR-[0-9]{4}-[0-9]{4,}$'
                        GROUP BY `Yr`
                    ) existing ON existing.`Yr` = YEAR(missing.`CreatedAt`)
                    WHERE missing.`TicketNumber` IS NULL OR TRIM(missing.`TicketNumber`) = ''
                ) ranked ON sr.`Id` = ranked.`Id`
                SET sr.`TicketNumber` = CONCAT(
                    'SR-',
                    LPAD(ranked.`Yr`, 4, '0'),
                    '-',
                    LPAD(ranked.`Seq`, GREATEST(4, CHAR_LENGTH(CAST(ranked.`Seq` AS CHAR))), '0')
                );
            ");

            // Initialize ticket_sequences with the highest allocated number per year.
            migrationBuilder.Sql(@"
                INSERT INTO `ticket_sequences` (`Year`, `LastNumber`)
                SELECT
                    CAST(SUBSTRING_INDEX(SUBSTRING_INDEX(`TicketNumber`, '-', 2), '-', -1) AS UNSIGNED) AS `Yr`,
                    MAX(CAST(SUBSTRING_INDEX(`TicketNumber`, '-', -1) AS UNSIGNED)) AS `MaxSeq`
                FROM `service_requests`
                WHERE `TicketNumber` REGEXP '^SR-[0-9]{4}-[0-9]{4,}$'
                GROUP BY `Yr`
                ON DUPLICATE KEY UPDATE
                    `LastNumber` = GREATEST(`ticket_sequences`.`LastNumber`, VALUES(`LastNumber`));
            ");

            migrationBuilder.AlterColumn<string>(
                name: "TicketNumber",
                table: "service_requests",
                type: "varchar(30)",
                maxLength: 30,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "varchar(30)",
                oldMaxLength: 30,
                oldNullable: true)
                .Annotation("MySql:CharSet", "utf8mb4")
                .OldAnnotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_service_requests_TicketNumber",
                table: "service_requests",
                column: "TicketNumber",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ticket_sequences");

            migrationBuilder.DropIndex(
                name: "IX_service_requests_TicketNumber",
                table: "service_requests");

            migrationBuilder.DropColumn(
                name: "TicketNumber",
                table: "service_requests");
        }
    }
}
