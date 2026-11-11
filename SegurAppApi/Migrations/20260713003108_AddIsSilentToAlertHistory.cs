using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SegurAppApi.Migrations
{
    /// <inheritdoc />
    public partial class AddIsSilentToAlertHistory : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsSilent",
                table: "AlertHistories",
                type: "boolean",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "IsSilent",
                table: "AlertHistories");
        }
    }
}
