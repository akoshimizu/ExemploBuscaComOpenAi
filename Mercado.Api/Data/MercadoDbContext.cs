using Mercado.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace Mercado.Api.Data;

public class MercadoDbContext(DbContextOptions<MercadoDbContext> options) : DbContext(options)
{
    public DbSet<Categoria> Categorias => Set<Categoria>();
    public DbSet<Produto> Produtos => Set<Produto>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Categoria>().Property(c => c.Nome).HasMaxLength(100).IsRequired();

        modelBuilder.Entity<Produto>(entity =>
        {
            entity.Property(p => p.Nome).HasMaxLength(100).IsRequired();
            entity.Property(p => p.Preco).HasPrecision(12, 2);
            entity.HasOne(p => p.Categoria)
                .WithMany(c => c.Produtos)
                .HasForeignKey(p => p.CategoriaId)
                .OnDelete(DeleteBehavior.Restrict);
        });
    }
}
