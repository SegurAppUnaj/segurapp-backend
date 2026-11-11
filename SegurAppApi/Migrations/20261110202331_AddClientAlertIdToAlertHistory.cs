using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SegurAppApi.Migrations
{
    /// <inheritdoc />
    public partial class AddClientAlertIdToAlertHistory : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_AlertHistories_UserId",
                table: "AlertHistories");

            migrationBuilder.AddColumn<string>(
                name: "ClientAlertId",
                table: "AlertHistories",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_AlertHistories_UserId_ClientAlertId",
                table: "AlertHistories",
                columns: new[] { "UserId", "ClientAlertId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_AlertHistories_UserId_ClientAlertId",
                table: "AlertHistories");

            migrationBuilder.DropColumn(
                name: "ClientAlertId",
                table: "AlertHistories");

            migrationBuilder.CreateIndex(
                name: "IX_AlertHistories_UserId",
                table: "AlertHistories",
                column: "UserId");
        }
    }
}
