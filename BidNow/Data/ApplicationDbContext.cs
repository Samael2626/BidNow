using BidNow.Models;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace BidNow.Data;

public class ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
    : IdentityDbContext<ApplicationUser>(options)
{
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Auction> Auctions => Set<Auction>();
    public DbSet<AuctionImage> AuctionImages => Set<AuctionImage>();
    public DbSet<Bid> Bids => Set<Bid>();
    public DbSet<Rating> Ratings => Set<Rating>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        // Todas las fechas del modelo se guardan y se leen como UTC
        configurationBuilder.Properties<DateTime>().HaveConversion<UtcDateTimeConverter>();
    }

    protected override void OnModelCreating(ModelBuilder builder)
    {
        // Primero la configuracion de Identity (tablas AspNet*)
        base.OnModelCreating(builder);

        ConfigureCategory(builder);
        ConfigureAuction(builder);
        ConfigureAuctionImage(builder);
        ConfigureBid(builder);
        ConfigureRating(builder);
    }

    private static void ConfigureCategory(ModelBuilder builder)
    {
        builder.Entity<Category>(entity =>
        {
            entity.HasIndex(c => c.Name).IsUnique();
        });
    }

    private static void ConfigureAuction(ModelBuilder builder)
    {
        builder.Entity<Auction>(entity =>
        {
            entity.ToTable(t => t.HasCheckConstraint(
                "CK_Auction_Prices", "StartingPrice > 0 AND MinIncrement > 0 AND CurrentPrice >= StartingPrice"));

            // Restrict en todas las FK hacia usuarios: borrar un usuario nunca borra subastas en cascada
            entity.HasOne(a => a.Seller)
                .WithMany(u => u.AuctionsSold)
                .HasForeignKey(a => a.SellerId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(a => a.Winner)
                .WithMany(u => u.AuctionsWon)
                .HasForeignKey(a => a.WinnerId)
                .OnDelete(DeleteBehavior.Restrict);

            // No se puede borrar una categoria que tenga subastas
            entity.HasOne(a => a.Category)
                .WithMany(c => c.Auctions)
                .HasForeignKey(a => a.CategoryId)
                .OnDelete(DeleteBehavior.Restrict);

            // Catalogo y worker de cierre filtran por estado y fecha de fin
            entity.HasIndex(a => new { a.Status, a.EndsAt });
            entity.HasIndex(a => a.CategoryId);
        });
    }

    private static void ConfigureAuctionImage(ModelBuilder builder)
    {
        builder.Entity<AuctionImage>(entity =>
        {
            // Las imagenes si se borran con la subasta (solo se borran subastas Draft sin pujas)
            entity.HasOne(i => i.Auction)
                .WithMany(a => a.Images)
                .HasForeignKey(i => i.AuctionId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasIndex(i => new { i.AuctionId, i.SortOrder });
        });
    }

    private static void ConfigureBid(ModelBuilder builder)
    {
        builder.Entity<Bid>(entity =>
        {
            entity.ToTable(t => t.HasCheckConstraint("CK_Bid_Amount", "Amount > 0"));

            // Restrict: la base de datos tambien impide borrar una subasta que tiene pujas
            entity.HasOne(b => b.Auction)
                .WithMany(a => a.Bids)
                .HasForeignKey(b => b.AuctionId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(b => b.Bidder)
                .WithMany(u => u.Bids)
                .HasForeignKey(b => b.BidderId)
                .OnDelete(DeleteBehavior.Restrict);

            // Buscar la mayor puja de una subasta es la consulta mas frecuente
            entity.HasIndex(b => new { b.AuctionId, b.Amount });
        });
    }

    private static void ConfigureRating(ModelBuilder builder)
    {
        builder.Entity<Rating>(entity =>
        {
            entity.ToTable(t => t.HasCheckConstraint(
                "CK_Rating_Score", $"Score BETWEEN {Rating.MinScore} AND {Rating.MaxScore}"));

            entity.HasOne(r => r.Auction)
                .WithMany(a => a.Ratings)
                .HasForeignKey(r => r.AuctionId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(r => r.FromUser)
                .WithMany(u => u.RatingsGiven)
                .HasForeignKey(r => r.FromUserId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(r => r.ToUser)
                .WithMany(u => u.RatingsReceived)
                .HasForeignKey(r => r.ToUserId)
                .OnDelete(DeleteBehavior.Restrict);

            // Cada usuario califica una sola vez por subasta
            entity.HasIndex(r => new { r.AuctionId, r.FromUserId }).IsUnique();
            entity.HasIndex(r => r.ToUserId);
        });
    }
}
