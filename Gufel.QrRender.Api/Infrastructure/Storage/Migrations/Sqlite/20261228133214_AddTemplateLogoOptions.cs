using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Gufel.QrRender.Api.Infrastructure.Storage.Migrations.Sqlite
{
    /// <inheritdoc />
    public partial class AddTemplateLogoOptions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "LogoBackground",
                table: "Templates",
                type: "TEXT",
                maxLength: 32,
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "LogoPadding",
                table: "Templates",
                type: "REAL",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "LogoBackground",
                table: "Templates");

            migrationBuilder.DropColumn(
                name: "LogoPadding",
                table: "Templates");
        }
    }
}
