using System;
using System.Collections.Concurrent;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.SignalR;

namespace DoAnCS.Hubs
{
    public class UserSessionHub : Hub
    {
        // Tracks active connections for each UserID: UserID -> Dictionary of ConnectionID -> (SessionId, LoginTime)
        private static readonly ConcurrentDictionary<int, ConcurrentDictionary<string, (string SessionId, long LoginTime)>> UserConnections = new();

        // Theo dõi các kết nối tab khách vãng lai chưa đăng nhập (ConnectionId -> ConnectedAtUtcTicks)
        private static readonly ConcurrentDictionary<string, long> GuestConnections = new();

        public override async Task OnConnectedAsync()
        {
            var httpContext = Context.GetHttpContext();
            var user = httpContext?.User;

            if (user != null && user.Identity != null && user.Identity.IsAuthenticated)
            {
                var userIdClaim = user.FindFirst("UserID")?.Value;
                var sessionIdClaim = user.FindFirst("SessionId")?.Value;
                var loginTimeClaim = user.FindFirst("LoginTime")?.Value;

                if (int.TryParse(userIdClaim, out int userId) && userId > 0)
                {
                    long loginTime = long.TryParse(loginTimeClaim, out long parsedLt) ? parsedLt : 0L;
                    RegisterAuthenticatedConnection(userId, Context.ConnectionId, sessionIdClaim ?? "default", loginTime);

                    // Check for conflicting sessions and logout older sessions if necessary
                    if (!string.IsNullOrEmpty(sessionIdClaim) && loginTime > 0)
                    {
                        await CheckSessionConflict(userId);
                    }
                }
                else
                {
                    RegisterGuestConnection(Context.ConnectionId);
                }
            }
            else
            {
                RegisterGuestConnection(Context.ConnectionId);
            }

            await base.OnConnectedAsync();
        }

        public override async Task OnDisconnectedAsync(Exception? exception)
        {
            var httpContext = Context.GetHttpContext();
            var user = httpContext?.User;
            int? parsedUserId = null;
            if (user != null && user.Identity != null && user.Identity.IsAuthenticated
                && int.TryParse(user.FindFirst("UserID")?.Value, out int uid))
            {
                parsedUserId = uid;
            }

            UnregisterConnection(Context.ConnectionId, parsedUserId);

            await base.OnDisconnectedAsync(exception);
        }

        private async Task CheckSessionConflict(int userId)
        {
            if (UserConnections.TryGetValue(userId, out var connections))
            {
                // Group active connections by their SessionId
                var activeSessions = connections.ToList()
                    .GroupBy(c => c.Value.SessionId)
                    .Select(g => new
                    {
                        SessionId = g.Key,
                        LoginTime = g.First().Value.LoginTime,
                        ConnectionIds = g.Select(c => c.Key).ToList()
                    })
                    .OrderBy(s => s.LoginTime) // Oldest first
                    .ToList();

                // If there are multiple active sessions at the same time
                if (activeSessions.Count > 1)
                {
                    // The oldest session gets kicked
                    var oldestSession = activeSessions.First();
                    
                    // Send ForceLogout to all connections of the oldest session
                    foreach (var connectionId in oldestSession.ConnectionIds)
                    {
                        await Clients.Client(connectionId).SendAsync("ForceLogout");
                    }
                }
            }
        }
        public static System.Collections.Generic.IEnumerable<string> GetConnectionIds(int userId)
        {
            if (UserConnections.TryGetValue(userId, out var connections))
            {
                return connections.Keys;
            }
            return Enumerable.Empty<string>();
        }

        public static void RegisterAuthenticatedConnection(int userId, string connectionId, string sessionId, long loginTime)
        {
            if (userId <= 0 || string.IsNullOrWhiteSpace(connectionId)) return;
            GuestConnections.TryRemove(connectionId, out _);
            var connections = UserConnections.GetOrAdd(userId, _ => new ConcurrentDictionary<string, (string, long)>());
            connections[connectionId] = (sessionId, loginTime);
        }

        public static void RegisterGuestConnection(string connectionId)
        {
            if (string.IsNullOrWhiteSpace(connectionId)) return;
            GuestConnections[connectionId] = DateTime.UtcNow.Ticks;
        }

        public static void UnregisterConnection(string connectionId, int? userId = null)
        {
            if (string.IsNullOrWhiteSpace(connectionId)) return;
            GuestConnections.TryRemove(connectionId, out _);

            if (userId.HasValue && userId.Value > 0)
            {
                if (UserConnections.TryGetValue(userId.Value, out var connections))
                {
                    connections.TryRemove(connectionId, out _);
                    if (connections.IsEmpty)
                    {
                        UserConnections.TryRemove(userId.Value, out _);
                    }
                }
                return;
            }

            foreach (var kv in UserConnections)
            {
                if (kv.Value.TryRemove(connectionId, out _) && kv.Value.IsEmpty)
                {
                    UserConnections.TryRemove(kv.Key, out _);
                }
            }
        }

        /// <summary>
        /// Thống kê số lượng người dùng đang trực tuyến thời gian thực hoàn toàn trên RAM (0 truy vấn CSDL).
        /// </summary>
        public static (int TotalOnline, int AuthenticatedUsers, int GuestTabs, int TotalConnections) GetOnlineStats()
        {
            int authUsers = 0;
            int authConns = 0;
            foreach (var kv in UserConnections)
            {
                int cnt = kv.Value.Count;
                if (cnt > 0)
                {
                    authUsers++;
                    authConns += cnt;
                }
            }
            int guestConns = GuestConnections.Count;
            return (authUsers + guestConns, authUsers, guestConns, authConns + guestConns);
        }
    }
}
