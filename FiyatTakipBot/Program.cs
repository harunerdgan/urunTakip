using HtmlAgilityPack;
using System.Globalization;
using System.Text.RegularExpressions;
using Telegram.Bot;

// 1. Ayarlar
string botToken = "9183856542:AAFZiztZk2jGMu4J-YcppjSpTguyphoisPE";
long chatId = 5370213013; // Kendi Chat ID'n

var botClient = new TelegramBotClient(botToken);
var httpClient = new HttpClient();
// Bazı siteler botları engellememesi için User-Agent ekliyoruz
httpClient.DefaultRequestHeaders.Add("User-Agent", "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120.0.0.0 Safari/537.36");

// 2. Takip Edilecek Ürünler Listesi
var urunler = new List<TakipUrun>
{
    new TakipUrun
    {
        Ad = "Örnek Ürün",
        Url = "https://www.akakce.com/monitor/en-ucuz-samsung-odyssey-g4-ls25bg400euxuf-25-1ms-240hz-fhd-hdr10-ips-g-sync-gaming-fiyati,2115942778.html",
        XPath = @"//*[@id=""pd_v8""]/astro-island/div/span[1]/span", // Fiyatın bulunduğu HTML elementinin XPath'i
        HedefFiyat = 6000.00m
    }
};

Console.WriteLine("Fiyat takip botu başlatıldı...");
await botClient.SendMessage(chatId, "🤖 Fiyat takip botu çalışmaya başladı!");

// 3. Sürekli Kontrol Döngüsü
while (true)
{
    foreach (var urun in urunler)
    {
        try
        {
            var html = await httpClient.GetStringAsync(urun.Url);
            var doc = new HtmlDocument();
            doc.LoadHtml(html);

            var fiyatNode = doc.DocumentNode.SelectSingleNode(urun.XPath);
            if (fiyatNode != null)
            {
                decimal guncelFiyat = FiyatiTemizle(fiyatNode.InnerText);
            
                Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] {urun.Ad} - Güncel: {guncelFiyat} TL");

                // İndirim kontrolü: Hedef fiyata ulaştıysa VEYA son fiyattan ucuzladıysa
                bool indirimeGirdiMi = (guncelFiyat <= urun.HedefFiyat && urun.SonFiyat != guncelFiyat)
                                       || (urun.SonFiyat > 0 && guncelFiyat < urun.SonFiyat);

                if (indirimeGirdiMi)
                {
                    string mesaj = $"🚨 **İNDİRİM ALARMI!**\n\n" +
                                   $"📦 Ürün: {urun.Ad}\n" +
                                   $"💰 Yeni Fiyat: {guncelFiyat} TL\n" +
                                   $"🎯 Hedef Fiyat: {urun.HedefFiyat} TL\n" +
                                   $"🔗 [Ürüne Git]({urun.Url})";

                    await botClient.SendMessage(chatId, mesaj, parseMode: Telegram.Bot.Types.Enums.ParseMode.Markdown);
                }

                urun.SonFiyat = guncelFiyat;
            }
            else
            {
                Console.WriteLine($"[HATA] {urun.Ad} için fiyat elementi bulunamadı. XPath'i kontrol et.");
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[HATA] {urun.Ad} kontrol edilirken sorun oluştu: {ex.Message}");
        }
    }

    // 5 dakika bekle (300.000 ms)
    await Task.Delay(TimeSpan.FromMinutes(5));
}

// Metin olarak gelen fiyatı (örn: "1.249,90 TL") decimal'e çeviren yardımcı metot
static decimal FiyatiTemizle(string rawPrice)
{
    // Sadece rakamları, nokta ve virgülü bırak
    string temiz = Regex.Replace(rawPrice, @"[^\d.,]", "");

    // Türkiye formatı (1.249,90) için binlik ayracı noktayı kaldır, virgülü noktaya çevir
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
