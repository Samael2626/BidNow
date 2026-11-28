using BidNow.Data;
using BidNow.Models;
using BidNow.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace BidNow.Services;

public class RatingService(ApplicationDbContext db, ILogger<RatingService> logger) : IRatingService
{
    private static readonly AuctionStatus[] RateableStatuses = [AuctionStatus.Closed, AuctionStatus.Delivered];

    public async Task<RatingPanelViewModel?> GetPanelAsync(int auctionId, string userId)
    {
        var auction = await db.Auctions.AsNoTracking()
            .Where(a => a.Id == auctionId && a.WinnerId != null && RateableStatuses.Contains(a.Status))
            .Select(a => new
            {
                a.Id,
                a.Status,
                a.SellerId,
                SellerName = a.Seller.DisplayName,
                WinnerId = a.WinnerId!,
                WinnerName = a.Winner!.DisplayName
            })
            .FirstOrDefaultAsync();

        if (auction is null || (userId != auction.SellerId && userId != auction.WinnerId))
        {
            return null;
        }

        var isSeller = userId == auction.SellerId;
        var counterpartId = isSeller ? auction.WinnerId : auction.SellerId;
        var ratings = await db.Ratings.AsNoTracking()
            .Where(r => r.AuctionId == auctionId)
            .Select(r => new { r.FromUserId, FromName = r.FromUser.DisplayName, r.Score, r.Comment, r.CreatedAt })
            .ToListAsync();

        RatingItemViewModel? From(string fromId) => ratings
            .Where(r => r.FromUserId == fromId)
            .Select(r => new RatingItemViewModel(r.FromName, r.Score, r.Comment, r.CreatedAt))
            .FirstOrDefault();

        return new RatingPanelViewModel
        {
            AuctionId = auction.Id,
            Status = auction.Status,
            IsSeller = isSeller,
            CounterpartId = counterpartId,
            CounterpartName = isSeller ? auction.WinnerName : auction.SellerName,
            MyRating = From(userId),
            ReceivedRating = From(counterpartId)
        };
    }

    public async Task<ServiceResult> RateAsync(int auctionId, string fromUserId, int score, string? comment)
    {
        if (score is < Rating.MinScore or > Rating.MaxScore)
        {
            return ServiceResult.Fail("La calificación debe ser de 1 a 5.");
        }

        comment = string.IsNullOrWhiteSpace(comment) ? null : comment.Trim();
        if (comment?.Length > Rating.CommentMaxLength)
        {
            return ServiceResult.Fail($"El comentario puede tener máximo {Rating.CommentMaxLength} caracteres.");
        }

        var auction = await db.Auctions.AsNoTracking()
            .Where(a => a.Id == auctionId)
            .Select(a => new { a.Status, a.SellerId, a.WinnerId })
            .FirstOrDefaultAsync();
        if (auction is null)
        {
            return ServiceResult.NotFound();
        }

        if (!RateableStatuses.Contains(auction.Status) || auction.WinnerId is null)
        {
            return ServiceResult.Fail("Solo se califica cuando la subasta cerró con un ganador.");
        }

        // Solo participan vendedor y ganador, y cada uno califica al otro
        string toUserId;
        if (fromUserId == auction.SellerId)
        {
            toUserId = auction.WinnerId;
        }
        else if (fromUserId == auction.WinnerId)
        {
            toUserId = auction.SellerId;
        }
        else
        {
            return ServiceResult.Forbidden();
        }

        if (await db.Ratings.AnyAsync(r => r.AuctionId == auctionId && r.FromUserId == fromUserId))
        {
            return ServiceResult.Fail("Ya calificaste esta subasta.");
        }

        db.Ratings.Add(new Rating
        {
            AuctionId = auctionId,
            FromUserId = fromUserId,
            ToUserId = toUserId,
            Score = score,
            Comment = comment
        });

        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException ex)
        {
            // El indice unico (AuctionId, FromUserId) atrapa un doble envio simultaneo
            logger.LogWarning(ex, "Calificacion duplicada en subasta {AuctionId} por {UserId}", auctionId, fromUserId);
            return ServiceResult.Fail("Ya calificaste esta subasta.");
        }

        logger.LogInformation("Calificacion {Score} en subasta {AuctionId} de {From} a {To}",
            score, auctionId, fromUserId, toUserId);
        return ServiceResult.Ok();
    }

    public async Task<UserProfileViewModel?> GetProfileAsync(string userId)
    {
        var profile = await db.Users.AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => new UserProfileViewModel
            {
                UserId = u.Id,
                DisplayName = u.DisplayName,
                MemberSince = u.CreatedAt,
                RatingCount = u.RatingsReceived.Count,
                AverageRating = u.RatingsReceived.Average(r => (double?)r.Score),
                AuctionsSold = u.AuctionsSold.Count(a => a.WinnerId != null)
            })
            .FirstOrDefaultAsync();

        if (profile is null)
        {
            return null;
        }

        profile.RecentRatings = await db.Ratings.AsNoTracking()
            .Where(r => r.ToUserId == userId)
            .OrderByDescending(r => r.CreatedAt)
            .Take(UserProfileViewModel.RecentRatingsSize)
            .Select(r => new RatingItemViewModel(r.FromUser.DisplayName, r.Score, r.Comment, r.CreatedAt, r.Auction.Title))
            .ToListAsync();

        return profile;
    }
}
