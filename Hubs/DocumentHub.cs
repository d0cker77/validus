using Microsoft.AspNetCore.SignalR;

namespace ValidusWeb.Hubs
{
    public class DocumentHub : Hub
    {
        public Task JoinDocumentList() =>
        Groups.AddToGroupAsync(Context.ConnectionId, "document-list");

        public Task JoinUserGroup(int userId) =>
            Groups.AddToGroupAsync(Context.ConnectionId, $"user:{userId}");
    }
}
