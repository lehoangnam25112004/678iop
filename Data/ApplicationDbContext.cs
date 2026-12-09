using _678iop.Models;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace _678iop.Data;

public class ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
    : IdentityDbContext<ApplicationUser>(options)
{
    public DbSet<RolePermission> RolePermissions => Set<RolePermission>();

    public DbSet<Book> Books => Set<Book>();

    public DbSet<LoanSlip> LoanSlips => Set<LoanSlip>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.Entity<RolePermission>(entity =>
        {
            entity.ToTable("RolePermissions");
            entity.HasIndex(permission => new
            {
                permission.RoleId,
                permission.ControllerName,
                permission.ActionName
            }).IsUnique();
            entity.HasOne(permission => permission.Role)
                .WithMany()
                .HasForeignKey(permission => permission.RoleId)
                .OnDelete(DeleteBehavior.Cascade)
                .IsRequired();
        });

        modelBuilder.Entity<Book>(entity =>
        {
            entity.ToTable("Books", table =>
                table.HasCheckConstraint("CK_Books_PublicationYear", "\"PublicationYear\" BETWEEN 1 AND 9999"));
            entity.HasIndex(book => book.Code).IsUnique();
            entity.HasData(
                new Book { Id = 1, Code = "SACH001", Title = "Hành trình tri thức", Author = "Tác giả A", PublicationYear = 2020, IsCirculating = true },
                new Book { Id = 2, Code = "SACH002", Title = "Khám phá thiên nhiên", Author = "Tác giả B", PublicationYear = 2021, IsCirculating = true },
                new Book { Id = 3, Code = "SACH003", Title = "Những trang lịch sử", Author = "Tác giả C", PublicationYear = 2018, IsCirculating = false });
        });

        modelBuilder.Entity<LoanSlip>(entity =>
        {
            entity.ToTable("LoanSlips", table =>
            {
                table.HasCheckConstraint("CK_LoanSlips_Dates", "\"LoanDate\" <> '0001-01-01' AND \"DueDate\" <> '0001-01-01' AND \"DueDate\" >= \"LoanDate\"");
                table.HasCheckConstraint("CK_LoanSlips_LoanFee", "CAST(\"LoanFee\" AS REAL) >= 0");
            });
            entity.HasIndex(loan => loan.Code).IsUnique();
            entity.Property(loan => loan.LoanFee).HasPrecision(18, 2);
            entity.HasOne(loan => loan.Book)
                .WithMany(book => book.LoanSlips)
                .HasForeignKey(loan => loan.BookId)
                .OnDelete(DeleteBehavior.Restrict)
                .IsRequired();
            entity.HasData(
                new LoanSlip { Id = 1, Code = "PM001", BorrowerName = "Bạn đọc 01", LoanDate = new DateOnly(2026, 1, 5), DueDate = new DateOnly(2026, 1, 19), LoanFee = 10000m, BookId = 1 },
                new LoanSlip { Id = 2, Code = "PM002", BorrowerName = "Bạn đọc 02", LoanDate = new DateOnly(2026, 2, 1), DueDate = new DateOnly(2026, 2, 15), LoanFee = 15000m, BookId = 1 },
                new LoanSlip { Id = 3, Code = "PM003", BorrowerName = "Bạn đọc 03", LoanDate = new DateOnly(2026, 3, 10), DueDate = new DateOnly(2026, 3, 24), LoanFee = 0m, BookId = 2 });
        });
    }
}
