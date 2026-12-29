using HtmlAgilityPack;
using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using Telegram.Bot;

Console.WriteLine("YENI_SURUM_CALISTI");

// 1. Ayarlar (GitHub Secrets / Ortam Değişkenleri, yerel test için fallback)
string botToken = Environment.GetEnvironmentVariable("BOT_TOKEN")
    ?? "9183856542:AAFZiztZk2jGMu4J-YcppjSpTguyphoisPE";

string? chatIdEnv = Environment.GetEnvironmentVariable("CHAT_ID");
long chatId = long.TryParse(chatIdEnv, out long parsedChatId)
    ? parsedChatId
    : 5370213013;

bool sendStartMessage = string.Equals(
    Environment.GetEnvironmentVariable("SEND_START_MESSAGE"),
    "true",
    StringComparison.OrdinalIgnoreCase);

string statePath = "fiyatlar.json";

var botClient = new TelegramBotClient(botToken);
using var httpClient = new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
httpClient.DefaultRequestHeaders.Add("User-Agent",
    "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120.0.0.0 Safari/537.36");

// 2. Varsayılan Takip Listesi (fiyatlar.json yoksa kullanılır)
var varsayilanUrunler = new List<TakipUrun>
{
    new()
    {
        Ad = "Samsung Odyssey G4 25\" 240Hz",
        Url = "https://www.akakce.com/monitor/en-ucuz-samsung-odyssey-g4-ls25bg400euxuf-25-1ms-240hz-fhd-hdr10-ips-g-sync-gaming-fiyati,2115942778.html",
        XPath = @"//*[@id=""pd_v8""]/astro-island/div/span[1]/span",
        HedefFiyat = 6000.00m
    }
};

List<TakipUrun> urunler;
if (File.Exists(statePath))
{
    string json = await File.ReadAllTextAsync(statePath);
    urunler = JsonSerializer.Deserialize<List<TakipUrun>>(json) ?? varsayilanUrunler;
}
else
{
    urunler = varsayilanUrunler;
}

Console.WriteLine($"[{DateTime.UtcNow:yyyy-MM-dd HH:mm:ss} UTC] Tek seferlik fiyat kontrolü başladı.");

if (sendStartMessage)
{
    string baslangicMesaji = "🤖 *Fiyat takip botu çalışmaya başladı!*\n\n" +
                            $"📦 Takip edilen ürün sayısı: {urunler.Count}\n" +
                            "⏱️ Kontrol sıklığı: Her 30 dakikada bir";

    try
    {
        await botClient.SendMessage(chatId, baslangicMesaji, parseMode: Telegram.Bot.Types.Enums.ParseMode.Markdown);
        Console.WriteLine("[OK] Başlangıç mesajı gönderildi.");
    }
    catch (Exception tgEx)
    {
        Console.WriteLine($"[TG_HATA] Başlangıç mesajı gönderilemedi: {tgEx.Message}");
    }
}

// 3. Tek Seferlik Kontrol Döngüsü
foreach (var urun in urunler)
{
    try
    {
        var html = await httpClient.GetStringAsync(urun.Url);
        var doc = new HtmlDocument();
        doc.LoadHtml(html);

        var fiyatNode = doc.DocumentNode.SelectSingleNode(urun.XPath);
        if (fiyatNode is null)
        {
            Console.WriteLine($"[HATA] {urun.Ad} için fiyat elementi bulunamadı. XPath'i kontrol et.");
            continue;
        }

        decimal guncelFiyat = FiyatiTemizle(fiyatNode.InnerText);
        Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] {urun.Ad} - Güncel: {guncelFiyat} TL (Önceki: {urun.SonFiyat} TL)");

        if (guncelFiyat <= 0)
        {
            Console.WriteLine($"[UYARI] {urun.Ad} için geçerli fiyat okunamadı, SonFiyat güncellenmedi.");
            continue;
        }

        bool indirimeGirdiMi = (guncelFiyat <= urun.HedefFiyat && urun.SonFiyat != guncelFiyat)
                               || (urun.SonFiyat > 0 && guncelFiyat < urun.SonFiyat);

        if (indirimeGirdiMi)
        {
            string mesaj = $"🚨 *İNDİRİM ALARMI!*\n\n" +
                           $"📦 Ürün: {urun.Ad}\n" +
                           $"💰 Yeni Fiyat: {guncelFiyat} TL\n" +
                           $"🎯 Hedef Fiyat: {urun.HedefFiyat} TL\n" +
                           $"🔗 [Ürüne Git]({urun.Url})";

            try
            {
                await botClient.SendMessage(chatId, mesaj, parseMode: Telegram.Bot.Types.Enums.ParseMode.Markdown);
                Console.WriteLine("[OK] Telegram mesajı gönderildi.");
            }
            catch (Exception tgEx)
            {
                Console.WriteLine($"[TG_HATA] {tgEx}");
                throw;
            }
        }

        urun.SonFiyat = guncelFiyat;
    }
    catch (Exception ex)
    {
        Console.WriteLine($"[HATA] {urun.Ad} kontrol edilirken sorun oluştu: {ex.Message}");
    }
}

// 4. Güncel Durumu JSON Dosyasına Kaydet
var jsonOptions = new JsonSerializerOptions { WriteIndented = true };
await File.WriteAllTextAsync(statePath, JsonSerializer.Serialize(urunler, jsonOptions));
Console.WriteLine($"Durum {statePath} dosyasına kaydedildi.");

// Metin olarak gelen fiyatı (örn: "1.249,90 TL") decimal'e çeviren yardımcı metot
static decimal FiyatiTemizle(string rawPrice)
{
    string temiz = Regex.Replace(rawPrice, @"[^\d.,]", "");

    if (temiz.Contains(',') && temiz.Contains('.'))
    {
        temiz = temiz.Replace(".", "").Replace(",", ".");
    }
    else if (temiz.Contains(','))
    {
        temiz = temiz.Replace(",", ".");
    }

    return decimal.TryParse(temiz, NumberStyles.Any, CultureInfo.InvariantCulture, out decimal sonuc)
        ? sonuc
        : 0;
}

class TakipUrun
{
    public string Ad { get; set; } = string.Empty;
    public string Url { get; set; } = string.Empty;
    public string XPath { get; set; } = string.Empty;
    public decimal HedefFiyat { get; set; }
    public decimal SonFiyat { get; set; } = 0;
}
