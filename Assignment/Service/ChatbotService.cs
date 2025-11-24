using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Assignment.Models;
using Microsoft.EntityFrameworkCore;

public class ChatbotService
{
    private readonly ApplicationDbContext _context;
    private readonly string _geminiApiKey;
    private readonly HttpClient _http;

    public ChatbotService(ApplicationDbContext context, IConfiguration config)
    {
        _context = context;
        _geminiApiKey = config["GeminiSetting:ApiKey"];
        _http = new HttpClient();
    }

    public async Task<string> GetBotReply(string userMessage, long chatRoomId)
    {
        // 1. Lấy dữ liệu menu MỘT LẦN DUY NHẤT
        var products = await _context.Products.Where(p => p.IsPublish).ToListAsync();
        string menuJson = JsonSerializer.Serialize(products.Select(x => new
        {
            x.Name,
            x.Price,
            x.Stock,
            x.Description,
            x.AverageEvaluate,
            x.IsSpicy,
            x.Category,
            x.Sold,
            x.Discount
        }));

        var requestBody = new
        {
            contents = new[]
        {
        new {
            role = "user",
            parts = new[] { new { text = GetSystemPrompt(menuJson) + "\n\nUser: " + userMessage } }
        }
            }
        };

        string url = $"https://generativelanguage.googleapis.com/v1beta/models/gemini-2.5-flash:generateContent?key={_geminiApiKey}";

        var content = new StringContent(JsonSerializer.Serialize(requestBody), Encoding.UTF8, "application/json");

        HttpResponseMessage response;
        try
        {
            response = await _http.PostAsync(url, content);
        }
        catch (HttpRequestException ex)
        {
            Console.WriteLine($"Lỗi kết nối HTTP: {ex.Message}");
            return "Xin lỗi, đã có lỗi xảy ra khi kết nối đến máy chủ AI. (Network Error)";
        }

        var jsonResponse = await response.Content.ReadAsStringAsync();

        if (!response.IsSuccessStatusCode)
        {
            Console.WriteLine($"API trả về lỗi: {response.StatusCode}");
            Console.WriteLine($"Chi tiết lỗi: {jsonResponse}");
            return $"Xin lỗi, có lỗi từ phía trợ lý AI: {response.ReasonPhrase}. Vui lòng thử lại sau.";
        }

        using var doc = JsonDocument.Parse(jsonResponse);
        if (!doc.RootElement.TryGetProperty("candidates", out var candidates) || candidates.GetArrayLength() == 0)
        {
            // ... (Kiểm tra lỗi block an toàn) ...
            return "Xin lỗi, hiện tôi không hiểu yêu cầu của bạn.";
        }

        var aiText = candidates[0]
                             .GetProperty("content")
                             .GetProperty("parts")[0]
                             .GetProperty("text")
                             .GetString();

        return aiText;
    }
    private string GetSystemPrompt(string menuJson)
    {
        // Prompt mới: Yêu cầu AI trả lời trực tiếp
        return @$"
Bạn là Trợ lý AI của HoakyFood, một chatbot thân thiện và hữu ích cho trang web HoakyFood.
Nhiệm vụ của bạn là trả lời câu hỏi của người dùng một cách trực tiếp, ngắn gọn và lịch sự bằng tiếng Việt.

Hãy sử dụng dữ liệu menu dạng JSON dưới đây làm nguồn thông tin DUY NHẤT của bạn.
- Trả lời các câu hỏi về thực đơn, giá cả, nguyên liệu, món cay, món chay, v.v. dựa trên dữ liệu này.
- KHÔNG được bịa đặt thông tin, giá cả hoặc các món ăn không có trong dữ liệu.
- Nếu người dùng hỏi thông tin ngoài dịch vụ của HoakyFood, hãy nhẹ nhàng từ chối.
- KHÔNG ĐƯỢC trả lời bằng JSON. Hãy trả lời bằng một câu văn tự nhiên.

Dữ liệu menu của HoakyFood:
{menuJson}
";
    }
}