using BidNow.Services;
using Microsoft.AspNetCore.SignalR;

namespace BidNow.Hubs;

public class AuctionNotifier(IHubContext<AuctionHub> hub, ILogger<AuctionNotifier> logger) : IAuctionNotifier
{
    public const string BidPlacedEvent = "BidPlaced";
    public const string OutbidEvent = "Outbid";
    public const string AuctionClosedEvent = "AuctionClosed";
    public const string AuctionWonEvent = "AuctionWon";

    public async Task BidPlacedAsync(BidPlacedResult bid)
    {
        var message = new BidPlacedMessage(
            bid.AuctionId,
            bid.Amount,
            ColombiaFormat.Money(bid.Amount),
            bid.BidCount,
            bid.EndsAt.ToString("o"),
            ColombiaFormat.Date(bid.EndsAt),
            bid.MinNextBid,
            ColombiaFormat.Money(bid.MinNextBid),
            bid.WasExtended,
            new LiveBidItem(bid.BidderAlias, ColombiaFormat.Money(bid.Amount), ColombiaFormat.Date(bid.PlacedAt)));

        await SafeSendAsync(() => hub.Clients.Group(AuctionHub.GroupName(bid.AuctionId))
            .SendAsync(BidPlacedEvent, message));

        // Clients.User usa el NameIdentifier del usuario: le llega en todas sus pestanas abiertas
        if (bid.PreviousLeaderId is not null)
        {
            var outbid = new OutbidMessage(bid.AuctionId, bid.AuctionTitle, ColombiaFormat.Money(bid.Amount));
            await SafeSendAsync(() => hub.Clients.User(bid.PreviousLeaderId).SendAsync(OutbidEvent, outbid));
        }
    }

    public async Task AuctionClosedAsync(ClosedAuctionResult closed)
    {
        var finalPrice = ColombiaFormat.Money(closed.FinalPrice);
        await SafeSendAsync(() => hub.Clients.Group(AuctionHub.GroupName(closed.AuctionId))
            .SendAsync(AuctionClosedEvent, new AuctionClosedMessage(closed.AuctionId, closed.WinnerAlias, finalPrice)));

        if (closed.WinnerId is not null)
        {
            await SafeSendAsync(() => hub.Clients.User(closed.WinnerId)
                .SendAsync(AuctionWonEvent, new AuctionWonMessage(closed.AuctionId, closed.Title, finalPrice)));
        }
    }

    // Una falla de tiempo real no debe deshacer ni romper una puja o un cierre ya guardados
    private async Task SafeSendAsync(Func<Task> send)
    {
        try
        {
            await send();
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "No se pudo enviar un evento de SignalR");
        }
    }
}
