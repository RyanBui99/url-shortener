using Microsoft.EntityFrameworkCore;

namespace UrlShortener.Api.Data;

public sealed class LinksDbContext(DbContextOptions<LinksDbContext> options) : DbContext(options)
{
    public DbSet<Link> Links => Set<Link>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var linkEntity = modelBuilder.Entity<Link>();
        // LinkService sets a time-ordered UUID v7, so EF Core must not generate the id.
        linkEntity.Property(link => link.Id).ValueGeneratedNever();
        linkEntity.Property(link => link.Code).HasMaxLength(Link.MaxCodeLength);
        linkEntity.Property(link => link.Url).HasMaxLength(Link.MaxUrlLength);
        linkEntity.HasIndex(link => link.Code).IsUnique();
    }
}
