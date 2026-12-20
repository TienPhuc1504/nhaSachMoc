using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using MVC_nhaSach.Models;
using MVC_nhaSach.Models.Enums;

namespace MVC_nhaSach.Data;

public class ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
    : IdentityDbContext<ApplicationUser>(options)
{
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Book> Books => Set<Book>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<OrderDetail> OrderDetails => Set<OrderDetail>();
    public DbSet<TeamMember> TeamMembers => Set<TeamMember>();
    public DbSet<UserAddress> UserAddresses => Set<UserAddress>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<Category>()
            .HasIndex(category => category.Name)
            .IsUnique();

        builder.Entity<Category>()
            .HasMany(category => category.Books)
            .WithOne(book => book.Category)
            .HasForeignKey(book => book.CategoryId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Entity<Book>()
            .Property(book => book.Slug)
            .HasMaxLength(220);

        builder.Entity<Book>()
            .HasIndex(book => book.Slug)
            .IsUnique();

        builder.Entity<Book>()
            .Property(book => book.Price)
            .HasPrecision(18, 2);

        builder.Entity<Book>()
            .Property(book => book.CreatedDate)
            .HasDefaultValueSql("GETUTCDATE()");

        builder.Entity<TeamMember>()
            .HasIndex(member => member.StudentId)
            .IsUnique();

        builder.Entity<ApplicationUser>()
            .Property(user => user.FullName)
            .HasMaxLength(100);

        builder.Entity<ApplicationUser>()
            .Property(user => user.ShippingAddress)
            .HasMaxLength(300);

        builder.Entity<UserAddress>()
            .Property(address => address.Label)
            .HasMaxLength(30)
            .HasDefaultValue("Nhà riêng");

        builder.Entity<UserAddress>()
            .Property(address => address.RecipientName)
            .HasMaxLength(100);

        builder.Entity<UserAddress>()
            .Property(address => address.Phone)
            .HasMaxLength(20);

        builder.Entity<UserAddress>()
            .Property(address => address.AddressLine)
            .HasMaxLength(300);

        builder.Entity<UserAddress>()
            .Property(address => address.CreatedAt)
            .HasDefaultValueSql("GETUTCDATE()");

        builder.Entity<UserAddress>()
            .Property(address => address.UpdatedAt)
            .HasDefaultValueSql("GETUTCDATE()");

        builder.Entity<UserAddress>()
            .HasIndex(address => address.UserId)
            .IsUnique()
            .HasFilter("[IsDefault] = 1");

        builder.Entity<UserAddress>()
            .HasOne(address => address.User)
            .WithMany(user => user.Addresses)
            .HasForeignKey(address => address.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Entity<Order>()
            .Property(order => order.TotalAmount)
            .HasPrecision(18, 2);

        builder.Entity<Order>()
            .Property(order => order.Status)
            .HasConversion<string>()
            .HasMaxLength(30);

        builder.Entity<Order>()
            .Property(order => order.PaymentMethod)
            .HasConversion<string>()
            .HasMaxLength(30)
            .HasDefaultValue(PaymentMethod.Cod);

        builder.Entity<Order>()
            .Property(order => order.PaymentStatus)
            .HasConversion<string>()
            .HasMaxLength(30)
            .HasDefaultValue(PaymentStatus.Unpaid);

        builder.Entity<Order>()
            .Property(order => order.PaymentTransactionId)
            .HasMaxLength(100);

        builder.Entity<Order>()
            .Property(order => order.PaidUsdAmount)
            .HasPrecision(18, 2);

        builder.Entity<Order>()
            .HasIndex(order => order.PaymentTransactionId)
            .IsUnique()
            .HasFilter("[PaymentTransactionId] IS NOT NULL");

        builder.Entity<Order>()
            .Property(order => order.OrderDate)
            .HasDefaultValueSql("GETUTCDATE()");

        builder.Entity<Order>()
            .Property(order => order.Note)
            .HasMaxLength(500);

        builder.Entity<Order>()
            .HasOne(order => order.User)
            .WithMany(user => user.Orders)
            .HasForeignKey(order => order.UserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Entity<OrderDetail>()
            .HasKey(detail => new { detail.OrderId, detail.BookId });

        builder.Entity<OrderDetail>()
            .Property(detail => detail.UnitPrice)
            .HasPrecision(18, 2);

        builder.Entity<OrderDetail>()
            .HasOne(detail => detail.Order)
            .WithMany(order => order.OrderDetails)
            .HasForeignKey(detail => detail.OrderId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Entity<OrderDetail>()
            .HasOne(detail => detail.Book)
            .WithMany(book => book.OrderDetails)
            .HasForeignKey(detail => detail.BookId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
