using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MVC_nhaSach.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddBookSlug : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Slug",
                table: "Books",
                type: "nvarchar(220)",
                maxLength: 220,
                nullable: false,
                defaultValue: "");

            migrationBuilder.Sql(
                "UPDATE [Books] SET [Slug] = N'sach-temp-' + CAST([Id] AS nvarchar(20)) WHERE [Slug] = N'';");

            migrationBuilder.CreateIndex(
                name: "IX_Books_Slug",
                table: "Books",
                column: "Slug",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Books_Slug",
                table: "Books");

            migrationBuilder.DropColumn(
                name: "Slug",
                table: "Books");
        }
    }
}
