using Assignment.Models;
using Assignment.Utilities;
using MailKit.Search;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore; 
using System.Data;

namespace Assignment.Service
{
    public class RealtimeHub : Hub
    {
        private readonly ApplicationDbContext _context;
        private readonly ChatbotService _chatbotService; 
        private readonly ILogger<RealtimeHub> _logger; 

        // SỬA CONSTRUCTOR
        public RealtimeHub(ApplicationDbContext context, ChatbotService chatbotService, ILogger<RealtimeHub> logger)
        {
            _context = context;
            _chatbotService = chatbotService;
            _logger = logger;
        }

        public override async Task OnConnectedAsync()
        {
            await base.OnConnectedAsync();
        }

        public override async Task OnDisconnectedAsync(Exception? exception)
        {
            await base.OnDisconnectedAsync(exception);
        }

        public async Task ConnectPaymentTracking(string orderId)
        {
            var userId = CookieAuthHelper.GetUserId(Context.User);
            if (userId.HasValue && !string.IsNullOrEmpty(orderId))
            {
                await Groups.AddToGroupAsync(Context.ConnectionId, orderId);
            }
        }
        public async Task ConnectChatTracking(string? chatId, long? id)
        {
            // ... (Phần này giữ nguyên) ...
            var userId = CookieAuthHelper.GetUserId(Context.User);
            var userRole = CookieAuthHelper.GetRole(Context.User);
            if (!userId.HasValue && string.IsNullOrWhiteSpace(chatId) && !id.HasValue)
            {
                return;
            }

            ChatRoom? room = null;

            if (id.HasValue)
            {
                room = _context.ChatRooms.FirstOrDefault(cr => cr.Id == id);
            }
            else if (userId.HasValue)
            {
                room = _context.ChatRooms.FirstOrDefault(cr => cr.IsIdentification && cr.UserId == userId);
            }
            else if (!string.IsNullOrWhiteSpace(chatId))
            {
                room = _context.ChatRooms.FirstOrDefault(cr => !cr.IsIdentification && cr.ChatId == chatId);
            }

            if (room == null)
            {
                return;
            }

            await Groups.AddToGroupAsync(Context.ConnectionId, room?.Id.ToString() ?? string.Empty);
        }
        public async Task ConnectStaffChatTracking()
        {
            var userId = CookieAuthHelper.GetUserId(Context.User);
            var userRole = CookieAuthHelper.GetRole(Context.User);
            if (userId.HasValue && !string.IsNullOrWhiteSpace(userRole) && userRole == "Admin")
            {
                await Groups.AddToGroupAsync(Context.ConnectionId, "ChatStaff");
            }
        }

        public async Task SendMessage(long? id, string? chatId, string message)
        {
            var userId = CookieAuthHelper.GetUserId(Context.User);
            var userRole = CookieAuthHelper.GetRole(Context.User); // Sẽ là null hoặc "User"

            if (!userId.HasValue && string.IsNullOrWhiteSpace(chatId) && !id.HasValue)
            {
                return;
            }
            ChatRoom? room = null;
            if (id.HasValue)
            {
                room = _context.ChatRooms.FirstOrDefault(cr => cr.Id == id);
            }
            else if (userId.HasValue)
            {
                room = _context.ChatRooms.FirstOrDefault(cr => cr.IsIdentification && cr.UserId == userId);
            }
            else if (!string.IsNullOrWhiteSpace(chatId))
            {
                room = _context.ChatRooms.FirstOrDefault(cr => !cr.IsIdentification && cr.ChatId == chatId);
            }

            if (room == null || string.IsNullOrWhiteSpace(message))
            {
                return; // Không tìm thấy phòng hoặc tin nhắn rỗng
            }
            try
            {
                // 3. Lưu tin nhắn của User
                var userMessage = new ChatMessage
                {
                    ChatRoomId = room.Id,
                    Message = message,
                    IsFromUser = true,
                    CreatedAt = DateTime.UtcNow // Dùng UtcNow cho nhất quán
                };
                _context.ChatMessages.Add(userMessage);

                // 4. Cập nhật phòng chat
                room.UpdatedAt = DateTime.UtcNow;
                // room.IsRead = false; // XÓA DÒNG NÀY (Bot luôn đọc ngay)
                _context.ChatRooms.Update(room);

                // 5. Gửi tin nhắn của User về lại group (để user thấy)
                await Clients.Group(room.Id.ToString()).SendAsync("NewMessage", new
                {
                    room = room?.Id,
                    message,
                    IsFromUser = true
                });

                // 6. Lưu tin nhắn User vào DB
                await _context.SaveChangesAsync();

                // 7. GỌI BOT ĐỂ LẤY CÂU TRẢ LỜI
                string botReplyText = await _chatbotService.GetBotReply(message, room.Id);

                // 8. Lưu tin nhắn của Bot
                var botMessage = new ChatMessage
                {
                    ChatRoomId = room.Id,
                    Message = botReplyText,
                    IsFromUser = false, // Tin nhắn từ Bot
                    CreatedAt = DateTime.UtcNow
                };
                _context.ChatMessages.Add(botMessage);
                await _context.SaveChangesAsync(); // Lưu tin nhắn Bot

                // 9. Gửi tin nhắn của Bot về cho User
                await Clients.Group(room.Id.ToString()).SendAsync("NewMessage", new
                {
                    room = room?.Id,
                    message = botMessage.Message,
                    IsFromUser = false
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Lỗi khi xử lý SendMessage của chatbot.");
                // Gửi tin nhắn lỗi về cho người dùng
                await Clients.Caller.SendAsync("NewMessage", new
                {
                    room = room?.Id,
                    message = "Xin lỗi, tôi đang gặp lỗi kỹ thuật. Vui lòng thử lại sau.",
                    IsFromUser = false
                });
            }
        }
    }
}