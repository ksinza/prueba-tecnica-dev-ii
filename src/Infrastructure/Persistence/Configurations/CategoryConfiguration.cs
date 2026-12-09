using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PruebaTecnica.Domain.Entities;

namespace PruebaTecnica.Infrastructure.Persistence.Configurations;

public class CategoryConfiguration : IEntityTypeConfiguration<Category>
{
    public void Configure(EntityTypeBuilder<Category> builder)
    {
        builder.ToTable("Categories");
        builder.HasKey(c => c.CategoryId);

        builder.Property(c => c.CategoryName).IsRequired().HasMaxLength(50);
        builder.HasIndex(c => c.CategoryName).IsUnique();

        builder.Property(c => c.Description).HasMaxLength(500);
        builder.Property(c => c.Picture).HasColumnType("mediumblob");
    }
}
