using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PruebaTecnica.Domain.Entities;

namespace PruebaTecnica.Infrastructure.Persistence.Configurations;

public class ProductConfiguration : IEntityTypeConfiguration<Product>
{
    public void Configure(EntityTypeBuilder<Product> builder)
    {
        builder.ToTable("Products");
        builder.HasKey(p => p.ProductId);

        builder.Property(p => p.ProductName).IsRequired().HasMaxLength(100);
        builder.Property(p => p.QuantityPerUnit).HasMaxLength(50);
        builder.Property(p => p.UnitPrice).HasPrecision(10, 2);

        // Un producto pertenece a una categoría; no se permite borrar una categoría que tenga productos.
        builder.HasOne(p => p.Category)
            .WithMany(c => c.Products)
            .HasForeignKey(p => p.CategoryId)
            .OnDelete(DeleteBehavior.Restrict);

        // Índices pedidos: filtro por categoría y búsqueda por nombre.
        builder.HasIndex(p => p.CategoryId);
        builder.HasIndex(p => p.ProductName);
    }
}
