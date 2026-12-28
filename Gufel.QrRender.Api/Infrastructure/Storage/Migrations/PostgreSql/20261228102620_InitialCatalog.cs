using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Gufel.QrRender.Api.Infrastructure.Storage.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class InitialCatalog : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Assets",
                columns: table => new
                {
                    Id = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    Kind = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    Key = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    MediaType = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    Content = table.Column<byte[]>(type: "bytea", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Assets", x => x.Id);
                    table.UniqueConstraint("AK_Assets_Id_Kind", x => new { x.Id, x.Kind });
                });

            migrationBuilder.CreateTable(
                name: "CatalogMetadata",
                columns: table => new
                {
                    Key = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Value = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CatalogMetadata", x => x.Key);
                });

            migrationBuilder.CreateTable(
                name: "Graphics",
                columns: table => new
                {
                    AssetId = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    GraphicId = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Code = table.Column<int>(type: "integer", nullable: false),
                    GraphicData = table.Column<string>(type: "text", nullable: false),
                    GraphicSize = table.Column<int>(type: "integer", nullable: false),
                    TopLeft = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    TopRight = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    BottomLeft = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Graphics", x => new { x.AssetId, x.GraphicId });
                    table.ForeignKey(
                        name: "FK_Graphics_Assets_AssetId",
                        column: x => x.AssetId,
                        principalTable: "Assets",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Templates",
                columns: table => new
                {
                    Code = table.Column<int>(type: "integer", nullable: false),
                    Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    BodyColor = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    FrameColor = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    BallColor = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    BackgroundColor = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    QuietZonePixel = table.Column<int>(type: "integer", nullable: true),
                    QuietZoneModules = table.Column<int>(type: "integer", nullable: true),
                    BodyColorGradient = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    GradientOnEyes = table.Column<byte>(type: "smallint", nullable: true),
                    GradientType = table.Column<byte>(type: "smallint", nullable: true),
                    FrameAssetId = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    FrameAssetKind = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    BallAssetId = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    BallAssetKind = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    BodyAssetId = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    BodyAssetKind = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: true),
                    LogoAssetId = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    LogoAssetKind = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Templates", x => x.Code);
                    table.ForeignKey(
                        name: "FK_Templates_Assets_BallAssetId_BallAssetKind",
                        columns: x => new { x.BallAssetId, x.BallAssetKind },
                        principalTable: "Assets",
                        principalColumns: new[] { "Id", "Kind" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Templates_Assets_BodyAssetId_BodyAssetKind",
                        columns: x => new { x.BodyAssetId, x.BodyAssetKind },
                        principalTable: "Assets",
                        principalColumns: new[] { "Id", "Kind" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Templates_Assets_FrameAssetId_FrameAssetKind",
                        columns: x => new { x.FrameAssetId, x.FrameAssetKind },
                        principalTable: "Assets",
                        principalColumns: new[] { "Id", "Kind" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Templates_Assets_LogoAssetId_LogoAssetKind",
                        columns: x => new { x.LogoAssetId, x.LogoAssetKind },
                        principalTable: "Assets",
                        principalColumns: new[] { "Id", "Kind" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Assets_Kind_Key",
                table: "Assets",
                columns: new[] { "Kind", "Key" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Templates_BallAssetId",
                table: "Templates",
                column: "BallAssetId");

            migrationBuilder.CreateIndex(
                name: "IX_Templates_BallAssetId_BallAssetKind",
                table: "Templates",
                columns: new[] { "BallAssetId", "BallAssetKind" });

            migrationBuilder.CreateIndex(
                name: "IX_Templates_BodyAssetId",
                table: "Templates",
                column: "BodyAssetId");

            migrationBuilder.CreateIndex(
                name: "IX_Templates_BodyAssetId_BodyAssetKind",
                table: "Templates",
                columns: new[] { "BodyAssetId", "BodyAssetKind" });

            migrationBuilder.CreateIndex(
                name: "IX_Templates_FrameAssetId",
                table: "Templates",
                column: "FrameAssetId");

            migrationBuilder.CreateIndex(
                name: "IX_Templates_FrameAssetId_FrameAssetKind",
                table: "Templates",
                columns: new[] { "FrameAssetId", "FrameAssetKind" });

            migrationBuilder.CreateIndex(
                name: "IX_Templates_LogoAssetId",
                table: "Templates",
                column: "LogoAssetId");

            migrationBuilder.CreateIndex(
                name: "IX_Templates_LogoAssetId_LogoAssetKind",
                table: "Templates",
                columns: new[] { "LogoAssetId", "LogoAssetKind" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CatalogMetadata");

            migrationBuilder.DropTable(
                name: "Graphics");

            migrationBuilder.DropTable(
                name: "Templates");

            migrationBuilder.DropTable(
                name: "Assets");
        }
    }
}
