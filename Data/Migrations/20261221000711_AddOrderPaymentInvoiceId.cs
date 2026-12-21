using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MVC_nhaSach.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddOrderPaymentInvoiceId : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "PaymentInvoiceId",
                table: "Orders",
                type: "nvarchar(127)",
                maxLength: 127,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "PaymentInvoiceId",
                table: "Orders");
        }
    }
}
