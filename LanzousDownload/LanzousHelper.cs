using HtmlAgilityPack;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace LanzousDownload
{
    public static class LanzousHelper
    {

        private static int[] ips = new int[] { 218, 66, 60, 202, 204, 59, 61, 222, 221, 62, 63, 64, 112, 211 };

        private static Random random = new Random();

        private static LanzouHttpHandler handler = new LanzouHttpHandler(new HttpClientHandler()
        {
            AllowAutoRedirect = false,
            //UseCookies = false,
            AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate,
        });

        private static HttpClient WinClient = new HttpClient(handler) { Timeout = new TimeSpan(0, 0, 0, 5) };
        private static HttpClient Android4Client = new HttpClient(handler) { Timeout = new TimeSpan(0, 0, 0, 5) };

        private static HttpClient RedirectClient = new HttpClient(handler)
        { Timeout = new TimeSpan(0, 0, 0, 5) };

        //private const string MobileUA = "Mozilla/5.0 (Android 4.4; Mobile)";
        private const string MobileUA = "Mozilla/5.0 (Android 15; Mobile)";
        //private const string WinUA = "Mozilla/5.0 (compatible; MSIE 10.0; Windows NT 6.1; Trident/6.0)";
        private const string WinUA = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/135.0.0.0 Safari/537.36";
        private const string PwdRequireTip = "该文件需要密码。";
        private const string PwdRequire = "\"输入密码\"";
        const string LanzouDomain = "lanzouw.com";

        static LanzousHelper()
        {
            RedirectClient.DefaultRequestHeaders.Add("Accept-Language", "zh-CN");

            Android4Client.DefaultRequestHeaders.Add("User-Agent", MobileUA);
            WinClient.DefaultRequestHeaders.Add("User-Agent", WinUA);
        }

        private static string GetRandomIp()
        {
            return $"{ips[random.Next(0, ips.Length)]}.{random.Next(0, 255)}.{random.Next(0, 255)}.{random.Next(0, 255)}";
        }

        public static async Task<string> GetDirectUrl(string ShareId, string pwd = null)
        {
            //return (await GetMobileDirectUrl(ShareId)).content;

            if (pwd != null)
            {
                var result = await GetPCDirectUrl(ShareId, pwd);
                return (result.succeed||result.content=="密码不正确") ? result.content : await GetDirectUrl(ShareId);
            }
            else
            {
                var result = await GetMobileDirectUrl(ShareId);
                return result.succeed&&!string.IsNullOrEmpty(result.content) ? result.content : (await GetPCDirectUrl(ShareId)).content;
            }
        }

        //PC端请求4次

        public static async Task<(bool succeed, string content)> GetPCDirectUrl(string ShareId, string pwd = null)
        {
            try
            {
                var ip = GetRandomIp();

                var referer = $"https://{LanzouDomain}/{ShareId}";

                using (var requestMsg = handler.BuildHttpMsg(HttpMethod.Get, referer, ip))
                using (var responseMsg = await WinClient.SendAsync(requestMsg))
                {
                    var html = await (responseMsg).Content.ReadAsStringAsync();

                    if (html.Contains(PwdRequire)&&pwd==null)
                    {
                        return (false, PwdRequireTip);
                    }

                    if (html.Contains("跳转中..."))
                    {
                        referer = Regex.Match(html, @"window\.location\.href\s*=\s*""([^""]*)""")?.Groups[1]?.Value;

                        if (string.IsNullOrEmpty(referer))
                        {
                            return (false, "Failed to fetch secUrl.");
                        }

                        using (var reqMsg = handler.BuildHttpMsg(HttpMethod.Get, referer, ip))
                        using (var resMsg = await WinClient.SendAsync(reqMsg))
                            html = await (resMsg).Content.ReadAsStringAsync();

                    }

                    if (pwd==null)
                    {
                        //处理fnHtml
                        HtmlDocument doc = new HtmlDocument();
                        doc.LoadHtml(html);

                        // 使用 XPath 查询提取 iframe 的 src 属性
                        var fnUrl = doc.DocumentNode.SelectSingleNode(html.Contains("n_downlink") ? "//iframe[@class='n_downlink']" : "//iframe[@class='ifr2']")?.GetAttributeValue("src", null);
                        if (fnUrl == null)
                        {
                            return (false, "Failed to fetch fnUrl.");
                        }
                        referer = $"https://{LanzouDomain}{fnUrl}";

                        using (var resMsg = await WinClient.GetAsync(referer))
                            html = (await (resMsg).Content.ReadAsStringAsync());
                    }


                    var ajax = Regex.Match(html, @"/ajaxfile\.php\?file=([a-zA-Z0-9]{4,})").Value;

                    var sign = pwd==null ?
                        Regex.Match(html, @"var wp_sign = '([A-Za-z0-9_]{6,})';")?.Groups[1]?.Value :
                        //Regex.Match(html, @"\*/(.*)'sign':'([A-Za-z0-9_]{6,})'", RegexOptions.Singleline)?.Groups[2]?.Value;
                        Regex.Match(html, @"var isngis = '([A-Za-z0-9_]{6,})';")?.Groups[1]?.Value;

                    if (string.IsNullOrEmpty(ajax)||string.IsNullOrEmpty(sign))
                    {
                        return (false, "failed fetch ajax or sign.");
                    }

                    var result = await ajaxResponse(ajax, sign, ip, referer, pwd);

                    return result;
                }
            }
            catch (Exception e)
            {
#if !DEBUG
                return (false, e.Message);
#else
                throw;
#endif
            }
        }

        public static async Task<(bool succeed, string content)> ajaxResponse(string file, string sign, string ip = null, string referer = null, string pwd = null)
        {
            try
            {
                if (!file.StartsWith("/ajaxfile.php?file="))
                {
                    file = "/ajaxfile.php?file="+ file;
                }

                using (var reqMsg = handler.BuildHttpMsg(HttpMethod.Post, $"https://{LanzouDomain}{file}", ip,
                    new StringContent($"action=downprocess&sign={sign}{(pwd != null ? "&p=" + pwd : "")}",
                        Encoding.UTF8, "application/x-www-form-urlencoded")))
                {

                    if (referer!=null)
                        reqMsg.Headers.Add("Referer", referer);
                    //reqMsg.Headers.Add("Referer", $"https://{LanzouDomain}{referer}");

                    using (var resMsg = await WinClient.SendAsync(reqMsg))
                    {
                        var r = await (resMsg).Content.ReadAsAsync<JObject>();

                        if (r.Value<int>("zt") == 1)
                        {
                            return (true, await GetRedirectUrl($"{r.Value<string>("dom")}/file/{r.Value<string>("url")}", WinUA, ip));
                        }
                        return (false, r.Value<string>("inf"));
                    }
                }
            }
            catch (Exception e)
            {
#if !DEBUG
                return (false, e.Message);
#else
                throw;
#endif
            }
        }

        //无密码非APK请求3次,旧版请求2次

        public static async Task<(bool succeed, string content)> GetMobileDirectUrl(string ShareId)
        {
            try
            {
                var ip = GetRandomIp();
res:

//Debug.Print("Send");
                using (var requestMsg = handler.BuildHttpMsg(HttpMethod.Get, $"https://{LanzouDomain}/{ShareId}", ip))
                {
                    using (var send = await Android4Client.SendAsync(requestMsg))
                    {
                        if (!send.IsSuccessStatusCode)
                        {
                            Debug.Print("Not SuccessStatusCode");
                            await Task.Delay(random.Next(50, 250));
                            goto res;
                        }

                        var html = await send.Content.ReadAsStringAsync();
                        //html = html.Replace("\n", "").Replace("\r", "");

                        if (html.Contains("跳转中..."))
                        {
                            var secUrl = Regex.Match(html, @"window\.location\.href\s*=\s*""([^""]*)""")?.Groups[1]?.Value;

                            if (string.IsNullOrEmpty(secUrl))
                            {
                                return (false, "Failed to fetch secUrl.");
                            }

                            using (var reqMsg = handler.BuildHttpMsg(HttpMethod.Get, secUrl, ip))
                            using (var resMsg = await Android4Client.SendAsync(reqMsg))
                                html = await (resMsg).Content.ReadAsStringAsync();

                        }

                        var doc = new HtmlDocument();
                        doc.LoadHtml(html);

                        var webtpUrl = doc?.DocumentNode?.SelectSingleNode("//a[@id='downurl']")?.GetAttributeValue("href", null);

                        if (webtpUrl == null)
                        {
                            return (false, "Failed to fetch webtpUrl.");
                        }

                        using (var reqMsg = handler.BuildHttpMsg(HttpMethod.Get, $"https://{LanzouDomain}{webtpUrl}", ip))
                        using (var resMsg = await Android4Client.SendAsync(reqMsg))
                        {
                            var middleHtml = await (resMsg).Content.ReadAsStringAsync();

                            if (middleHtml.Contains(PwdRequire))
                            {
                                return (false, PwdRequireTip);
                            }

                            var vkjxldMatch = Regex.Match(middleHtml, @"var vkjxld = '(.*?)';");
                            var hyggidMatch = Regex.Match(middleHtml, @"var hyggid = '(.*?)';");

                            if (!(vkjxldMatch.Success && hyggidMatch.Success))
                            {
                                return (false, "failed to fetch middle Url.");
                            }
                            string vkjxld = vkjxldMatch.Groups[1].Value;
                            string hyggid = hyggidMatch.Groups[1].Value;
                            string href = vkjxld + hyggid;


                            var MiddleUrl = vkjxld + hyggid;

                            Debug.Print($"MiddleUrl:\n{MiddleUrl}");


                            return (true, await GetRedirectUrl(MiddleUrl, MobileUA, ip));
                        }
                    }
                }
            }
            catch (Exception e)
            {
#if !DEBUG
                return (false, e.Message);
#else
                throw;
#endif
            }

        }

        private static async Task<string> GetRedirectUrl(string url, string ua = null, string ip = null)
        {
            //Debug.WriteLine($"PrepareUrl:{url}");

            using (var requestMsg = handler.BuildHttpMsg(HttpMethod.Get, url, ip??GetRandomIp(), null, ("User-Agent", ua)))
            //using (var requestMsg = handler.BuildHttpMsg(HttpMethod.Get, url, ip??GetRandomIp(), null))
            using (var responseMsg = await RedirectClient.SendAsync(requestMsg))
            {
                return responseMsg.Headers.Location?.ToString();//??await GetVerifyRedirectUrl(responseMsg);
            }
        }

        public static async Task<(bool succeed, string phpdisk_info)> GetPhpdisk_info(string username, string password)
        {
            try
            {
                var ip = GetRandomIp();

                var url = $"https://accounts.woozooo.com/accounts.php";

                string middleUrl = null;

                //task=uselogin&username=18886467783&password=1314520&ref=pc.woozooo.com
                using (var requestMsg = handler.BuildHttpMsg(HttpMethod.Post, url, ip,
                   new FormUrlEncodedContent(new Dictionary<string, string>
                   {
                       ["task"] = "uselogin",
                       ["username"] = username,
                       ["password"] = password,
                       ["ref"] = "pc.woozooo.com"
                   })))
                using (var responseMsg = await WinClient.SendAsync(requestMsg))
                {
                    if (responseMsg.IsSuccessStatusCode)
                    {
                        if (responseMsg?.Content?.Headers?.ContentType?.MediaType?.Contains("json")!=true)
                        {
                            return (false, $"Return Not Json.");
                        }

                        var json = await responseMsg.Content.ReadAsStringAsync();

                        using (var doc = JsonDocument.Parse(json))
                        {
                            var root = doc.RootElement;

                            if (root.TryGetProperty("msgs", out var msgs))
                            {
                                if (root.TryGetProperty("zt", out var zt) && zt.GetInt32() == 1)
                                    middleUrl=msgs.GetString();
                                else
                                    return (false, $"Login failed:{msgs.GetString()}");

                            }
                            else
                                return (false, $"Bad json:Not Found msgs.");
                        }

                    }
                    else
                    {
                        return (false, $"Bad response code:{responseMsg.StatusCode}");
                    }
                }

                if(string.IsNullOrEmpty(middleUrl))
                {
                    return (false, $"Failed to fetch middleUrl.");
                }
                else
                {
                    using (var requestMsg = handler.BuildHttpMsg(HttpMethod.Get, middleUrl, ip))
                    using (var responseMsg = await WinClient.SendAsync(requestMsg))
                    {
                        if (responseMsg.Headers.TryGetValues("Set-Cookie", out var cookies))
                        {
                            var phpdisk_info = cookies.FirstOrDefault(x => x.StartsWith("phpdisk_info"))
                            ?.Remove(0, "phpdisk_info=".Length)
                            ?.Split(';')
                            ?.FirstOrDefault();
                            return (phpdisk_info!=null, phpdisk_info??"Bad Cookies.");
                        }
                        else
                            return (false, $"Bad Middle Response.");
                    }
                }
            }
            catch (Exception e)
            {
#if !DEBUG
                return (false, e.Message);
#else
                throw;
#endif
            }
        }
    }
}



#region 旧版获取重定向
/*
         private static async Task<string> GetRedirectUrl(string url, string ua = null, string ip = null)
        {
            //Debug.WriteLine($"PrepareUrl:{url}");

            HttpWebRequest request = (HttpWebRequest)WebRequest.Create(url);
            request.Method = "GET";
            request.Headers.Clear();
            request.Timeout = 5000;

            if (ua!=null)
                request.UserAgent = ua;

            request.Headers.Add("X-Forwarded-For", ip??GetRandomIp());
            request.Headers.Add("Accept-Language", "zh-CN");
            request.AllowAutoRedirect = false;

            using (var res = await request.GetResponseAsync())
                return res.Headers["Location"];
        }
 */
#endregion

#region 旧版失效Mobile
/*
public static async Task<string> GetMobileDirectUrl(string ShareId)
{
    var ip = GetRandomIp();

res:

    var q0 = handler.BuildHttpMsg(HttpMethod.Get, $"https://{LanzouDomain}/tp/{ShareId}", ip);
    //Debug.Print("Send");
    var send = client.SendAsync(q0).Result;
    if (!send.IsSuccessStatusCode)
    {
        Debug.Print("Not SuccessStatusCode");
        Thread.Sleep(WebApiApplication.GlobalRandom.Next(50,250));
        goto res;
    }

    var html = await send.Content.ReadAsStringAsync();
    //html = html.Replace("\n", "").Replace("\r", "");

    if (html.Contains(PwdRequire))
    {
        return PwdRequireTip;
    }

    /*
    var vindex = html.IndexOf(Startvkjxld) + Startvkjxld.Length;
    var vkjxld = html.Substring(vindex, html.IndexOf(Endvkjxld) - vindex);

    var hindex = html.IndexOf(Starthyggid) + Startvkjxld.Length;
    var hyggid = html.Substring(hindex, html.IndexOf(Endhyggid) - hindex);

    var MiddleUrl = vkjxld + hyggid;
    */

//Debug.Print("Html:" + html);
/*
var jsClient = new ScriptEngine();

var jss = Regex.Match(html, "<script type=\"text/javascript\">(.+?)</script>", RegexOptions.Singleline);

//Debug.Print("JsCount:" + jss.Count);

/*
var js = "";
for (int i =0; i<jss.Count; i++)
{ 
    js += jss[i].Groups[1].Value + "\n";  
}
*/
/*
var js = jss.Groups[1].Value;
js = js.Substring(0, js.IndexOf("function") - 1);
//Debug.Print("Js:"+js);

jsClient.Execute(js);

var MiddleUrl = jsClient.GetGlobalValue<string>("vkjxld") + jsClient.GetGlobalValue<string>("hyggid");

Debug.Print($"MiddleUrl:\n{MiddleUrl}");

HttpWebRequest request = (HttpWebRequest)WebRequest.Create(MiddleUrl);
request.Method = "GET";
request.Headers.Clear();
request.UserAgent = MobileUA;
request.Headers.Add("X-Forwarded-For", ip);
request.Headers.Add("Accept-Language", "zh-CN");
request.AllowAutoRedirect = false;

return request.GetResponse().Headers["Location"];
}

/*
const string Startvkjxld = "var vkjxld = '";
const string Starthyggid = "var hyggid = '";
const string Endvkjxld = "';var tedomaina";
const string Endhyggid = "'; var domianload";
*/
#endregion

#region 旧版PC

//有密码文件(中速)请求3次
/*
public static async Task<string> GetPwdDirectUrl(string ShareId, string pwd)
{
    var ip = GetRandomIp();

    var q0 = handler.BuildHttpMsg(HttpMethod.Get, $"https://{LanzouDomain}/{ShareId}?p", ip);
    var html = await Win7Client.SendAsync(q0)
         .Result.Content.ReadAsStringAsync();

    var sign = Regex.Match(html, "var skdklds = '(.*?)';").Groups[1].Value;

    var action = Regex.Match(html, "{ 'action':'(.*)','sign':skdklds,'p':pwd }").Groups[1].Value;

    var r0 = handler.BuildHttpMsg(HttpMethod.Post, $"https://{LanzouDomain}/ajaxm.php", ip,
        new StringContent($"action={action}&sign={sign}&p={pwd}",
        Encoding.UTF8, "application/x-www-form-urlencoded"));

    r0.Headers.Add("Referer", $"https://{LanzouDomain}/{ShareId}?p");

    var r1 = Win7Client.SendAsync(r0).Result;
    var r = r1.Content.ReadAsAsync<JObject>().Result;

    //var r = NewClient.PostAsync($"https://{LanzouDomain}/ajaxm.php", s )
    //  .Result.Content.ReadAsAsync<JObject>().Result;

    // var r = await r0.Content.ReadAsAsync<JObject>();
    if (r.Value<int>("zt") == 1)
    {
        HttpWebRequest request = (HttpWebRequest)WebRequest.Create($"{r.Value<string>("dom")}/file/{r.Value<string>("url")}");
        request.Method = "GET";
        request.Headers.Clear();
        request.UserAgent = Win7UA;
        request.Headers.Add("X-Forwarded-For", ip);
        request.Headers.Add("Accept-Language", "zh-CN");
        request.AllowAutoRedirect = false;

        return request.GetResponse().Headers["Location"];
    }
    return r.Value<string>("inf"); 

}
*/
/*

public static async Task<string> GetPCDirectUrl(string ShareId)
{
    var ip = GetRandomIp();

    var q0 = handler.BuildHttpMsg(HttpMethod.Get, $"https://{LanzouDomain}/{ShareId}", ip);
    var html = NewClient.SendAsync(q0)
         .Result.Content.ReadAsStringAsync().Result;

    if (html.Contains(PwdRequire))
    {
        return PwdRequireTip;
    }


    html = html.Replace("\n", "")
        .Replace("\r", "")
        .Replace("<!--<iframe class=\"ifr2\" name=\"1\" src=\"/fn?v2\" frameborder=\"0\" scrolling=\"no\"></iframe>-->", "");
    var pi = html.IndexOf("/fn?");
    var fi = html.IndexOf("frameborder");
    var path = html.Substring(pi, fi - pi - 2);


    var mhtml = (await NewClient.GetAsync($"https://{LanzouDomain}{path}")
         .Result.Content.ReadAsStringAsync()).Replace("\n", "")
        .Replace("\r", "");

    var sign = Regex.Match(mhtml, "'sign':'(.*?)'").Groups[1].Value;

    var signs = Regex.Match(mhtml, "var ajaxdata = '(.*?)';").Groups[1].Value;
    var action = Regex.Match(mhtml, "'action':'(.*?)'").Groups[1].Value;
    var websign = Regex.Match(mhtml, "var ciucjdsdc = '(.*?)';").Groups[1].Value;
    var websignkey = Regex.Match(mhtml, "var aihidcms = '(.*?)';").Groups[1].Value;
    var ves = Regex.Match(mhtml, "'ves':([0-9]?)").Groups[1].Value;


    var r0 = handler.BuildHttpMsg(HttpMethod.Post, $"https://{LanzouDomain}/ajaxm.php", ip,
        new StringContent($"action={action}&signs={signs}&sign={sign}&websign={websign}&websignkey={websignkey}&ves={ves}",
        Encoding.UTF8, "application/x-www-form-urlencoded"));

    r0.Headers.Add("Referer", $"https://{LanzouDomain}{path}");

    var r1 = NewClient.SendAsync(r0).Result;
    var r = r1.Content.ReadAsAsync<JObject>().Result;

    //var r = NewClient.PostAsync($"https://{LanzouDomain}/ajaxm.php", s )
    //  .Result.Content.ReadAsAsync<JObject>().Result;

    // var r = await r0.Content.ReadAsAsync<JObject>();
    if (r.Value<int>("zt") == 1)
    {
        HttpWebRequest request = (HttpWebRequest)WebRequest.Create($"{r.Value<string>("dom")}/file/{r.Value<string>("url")}");
        request.Method = "GET";
        request.Headers.Clear();
        request.UserAgent = Win7UA;
        request.Headers.Add("X-Forwarded-For", ip);
        request.Headers.Add("Accept-Language", "zh-CN");
        request.AllowAutoRedirect = false;

        return request.GetResponse().Headers["Location"];
    }
    return r.Value<string>("inf"); 

}
 */
#endregion

/*
static string ExtractJavaScriptValue(HtmlDocument doc, string variableName)
{
    var scriptNode = doc.DocumentNode.SelectSingleNode($"//script[contains(text(),'{variableName}')]");
    if (scriptNode != null)
    {
        var scriptContent = scriptNode.InnerText;
        var start = scriptContent.IndexOf($"{variableName} = '") + $"{variableName} = '".Length;
        var end = scriptContent.IndexOf("'", start);
        return scriptContent.Substring(start, end - start);
    }
    return null;
}
*/