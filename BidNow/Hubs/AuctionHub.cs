using BidNow.Services;
using Microsoft.AspNetCore.SignalR;

namespace BidNow.Hubs;

// Canal de tiempo real. Importante: el hub NO recibe pujas. Las pujas entran por el
// endpoint POST (BidsController -> BidService) y el servidor emite los eventos con IHubContext.
// Asi toda puja pasa por la misma validacion, AntiForgery y rate limit.
public class AuctionHub(ICatalogService catalogService) : Hub
{
    public static string GroupName(int auctionId) => $"auction-{auctionId}";

    // El cliente lo llama al abrir el detalle y despues de cada reconexion
    // (al reconectar la conexion es nueva y pierde sus grupos)
    public async Task<AuctionLiveState?> JoinAuction(int auctionId)
    {
        var state = await catalogService.GetLiveStateAsync(auctionId);
        if (state is null)
        {
            // Subasta inexistente o no publica: no se une al grupo
            return null;
        }

        await Groups.AddToGroupAsync(Context.ConnectionId, GroupName(auctionId));
        return state;
    }

    public Task LeaveAuction(int auctionId) =>
        Groups.RemoveFromGroupAsync(Context.ConnectionId, GroupName(auctionId));
}
