using System.Text;

namespace Asoyon.Tests
{
    // A synthetic watch page with the shape measured on 2026-12-23: 1,418,027 bytes,
    // the <title> element at byte offset 827,418. It is ASCII, so bytes and characters are the same count.
    public static class AsoTitlePageFixture
    {
        public const int Length = 1418027;
        public const int TitleOffset = 827418;
        public const string RawTitle = "asoyon &amp; friends &#x30C6;&#x30B9;&#x30C8; &#39;4K&#39; &lt;3 - YouTube";
        public const string Title = "asoyon & friends \u30C6\u30B9\u30C8 '4K' <\u200B3 - YouTube";
        public const string TitleWithoutSite = "asoyon & friends \u30C6\u30B9\u30C8 '4K' <\u200B3";

        public static string Build()
        {
            StringBuilder page = new StringBuilder(Length);
            page.Append("<!DOCTYPE html><html style=\"font-size: 10px;font-family: Roboto, Arial, sans-serif;\" lang=\"en\"><head>");
            page.Append("<meta http-equiv=\"X-UA-Compatible\" content=\"IE=edge\"/>");
            page.Append("<script nonce=\"x\">var ytcfg={d:function(){return window.yt&&yt.config_||ytcfg.data_||(ytcfg.data_={})}};");
            page.Append("window.ytcsi={title:\"not the title\"};</script>");
            Fill(page, TitleOffset, "<script nonce=\"x\">if(window.ytcsi){window.ytcsi.tick('lpcs',null,'');}var cfg={\"title\":{\"simpleText\":\"decoy &amp; noise\"},\"k\":");
            page.Append("<title>").Append(RawTitle).Append("</title>");
            page.Append("<meta name=\"title\" content=\"decoy after the title\">");
            page.Append("<meta property=\"og:title\" content=\"decoy after the title\">");
            page.Append("<link rel=\"alternate\" type=\"application/json+oembed\" title=\"decoy after the title\">");
            page.Append("</head><body dir=\"ltr\"><script nonce=\"x\">var ytInitialPlayerResponse = {\"videoDetails\":{\"title\":\"decoy in the player response\"}};</script>");
            Fill(page, Length - 14, "<script nonce=\"x\">var ytInitialData = {\"contents\":{\"twoColumnWatchNextResults\":{\"results\":[{\"title\":{\"runs\":[{\"text\":\"decoy\"}]}}]}}};");
            page.Append("</body></html>");
            return page.ToString();
        }

        static void Fill(StringBuilder page, int until, string unit)
        {
            const string close = "0};</script>";
            int n = 0;
            while (page.Length + unit.Length + 8 + close.Length <= until)
            {
                page.Append(unit).Append(n.ToString("D8", System.Globalization.CultureInfo.InvariantCulture)).Append(close);
                n++;
            }
            page.Append(' ', until - page.Length);
        }
    }
}
