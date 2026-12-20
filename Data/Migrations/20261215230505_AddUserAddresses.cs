using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MVC_nhaSach.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddUserAddresses : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "UserAddresses",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UserId = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    Label = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false, defaultValue: "Nhà riêng"),
                    RecipientName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Phone = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    AddressLine = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    IsDefault = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UserAddresses", x => x.Id);
                    table.ForeignKey(
                        name: "FK_UserAddresses_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_UserAddresses_UserId",
                table: "UserAddresses",
                column: "UserId",
                unique: true,
                filter: "[IsDefault] = 1");

            migrationBuilder.Sql(@"
                INSERT INTO [UserAddresses] ([UserId], [Label], [RecipientName], [Phone], [AddressLine], [IsDefault], [CreatedAt], [UpdatedAt])
                SELECT
                    u.[Id],
                    N'Nhà riêng',
                    LEFT(CASE
                        WHEN LEN(LTRIM(RTRIM(ISNULL(u.[FullName], N'')))) > 0 THEN LTRIM(RTRIM(u.[FullName]))
                        ELSE ISNULL(u.[Email], ISNULL(u.[UserName], N'Khách hàng'))
                    END, 100),
                    LEFT(LTRIM(RTRIM(ISNULL(u.[PhoneNumber], N''))), 20),
                    LEFT(LTRIM(RTRIM(u.[ShippingAddress])), 300),
                    CAST(1 AS bit),
                    GETUTCDATE(),
                    GETUTCDATE()
                FROM [AspNetUsers] u
                WHERE LEN(LTRIM(RTRIM(ISNULL(u.[ShippingAddress], N'')))) > 0
                  AND NOT EXISTS (SELECT 1 FROM [UserAddresses] a WHERE a.[UserId] = u.[Id]);
            ");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "UserAddresses");
        }
    }
}
