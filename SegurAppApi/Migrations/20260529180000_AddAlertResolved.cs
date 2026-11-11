using System;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using SegurAppApi.Data;

#nullable disable

namespace SegurAppApi.Migrations
{
    [DbContext(typeof(SegurAppDbContext))]
    [Migration("20260529180000_AddAlertResolved")]
    public partial class AddAlertResolved : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsResolved",
                table: "AlertHistories",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTime>(
                name: "ResolvedAt",
                table: "AlertHistories",
                type: "timestamp with time zone",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(name: "IsResolved", table: "AlertHistories");
            migrationBuilder.DropColumn(name: "ResolvedAt", table: "AlertHistories");
        }
    }
}
