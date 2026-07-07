using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace LanzousDownload
{
    internal class LanzouHttpHandler : DelegatingHandler
    {
        HttpClientHandler clientHandler;
        public LanzouHttpHandler(HttpClientHandler innerHandler) : base(innerHandler)
        {
            clientHandler = innerHandler;
        }

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            var response = await base.SendAsync(request, cancellationToken);

            if (response.StatusCode==HttpStatusCode.OK&&response.Content != null)
            {

                var original = await response.Content.ReadAsStringAsync();
                if (original.StartsWith("<html><script>"))
                {
                    var (k, v) = ParseBlackVerifyStr(original);

                    clientHandler.CookieContainer.Add(request.RequestUri, new Cookie(k, v));

                    if (request.Content is StreamContent)
                        using (var oldContent = request.Content)
                        {
                            var stream = new MemoryStream();
                            await oldContent.CopyToAsync(stream);
                            stream.Position = 0;
                            request.Content = new StreamContent(stream);
                            foreach (var h in oldContent.Headers)
                            {
                                request.Content.Headers.Add(h.Key, h.Value);
                            }
                        }


                    using (response)
                        return await base.SendAsync(request, cancellationToken);
                }
            }

            return response;
        }

        internal HttpRequestMessage BuildHttpMsg(HttpMethod method, string url, string ip = null, HttpContent content = null, params (string k, string v)[] extraHeaders)
        {

            HttpRequestMessage r = new HttpRequestMessage(method, url);
            if (content != null)
            {
                r.Content = content;
            }
            if (ip != null)
            {
                //r.Headers.Remove("X-Forwarded-For");
                r.Headers.Add("X-Forwarded-For", ip);
            }

            foreach (var (k, v) in extraHeaders)
            {
                //r.Headers.Remove(k);
                r.Headers.Add(k, v);
            }

            return r;
        }

        private (string Key, string Value) ParseBlackVerifyStr(string html)
        {
            try
            {
                //Debug.WriteLine(html);  
                //var strs = html
                //     .Substring(html.IndexOf('[')+1, html.IndexOf(']') - html.IndexOf('[') - 1)
                //     .Split(',')
                //     .Select(x => x.Trim(' ', '\r', '\n', x.First()))
                //     //.Select(x => { Debug.WriteLine(x);return x; })
                //     .Select(x => Encoding.UTF8.GetString(Convert.FromBase64String(x)))
                //     .ToList();

                //var mask = strs.Aggregate("", (max, current) => current.Length > max.Length ? current : max);
                var mask = Encoding.UTF8.GetString(Convert.FromBase64String("MzAwMDE3NjAwMDg1NjAwNjA2MTUwMTUzMzAwMzY5MDAyNzgwMDM3NQ=="));

                //          var name = strs.Find(x => !x.StartsWith(";")&&x.EndsWith("="));
                var name = "acw_sc__v2";

                //         name = name.EndsWith("=") ? name.Substring(0, name.Length-1) : name;

                var pos1 = html.IndexOf('\'');

                string arg1 = html
                    .Substring(pos1+1, html.IndexOf('\'', pos1+1) - pos1 - 1);
                Debug.Print($"arg1:{arg1}");
                //var posListStart = html.IndexOf("posList");

                //var posList = html.Substring(
                //    html.IndexOf('[', posListStart)+1,
                //    html.IndexOf(']', posListStart) - html.IndexOf('[', posListStart) -1
                //    )
                //    .Split(',')
                //    .Select(x => Convert.ToInt32(x, 16))
                //    .ToArray();

                var posList = new int[] {
                0xf,0x23,0x1d,0x18,0x21,0x10,0x1,0x26,0xa,
                0x9,0x13,0x1f,0x28,0x1b,0x16,0x17,0x19,0xd,0x6,0xb,0x27,0x12,
                0x14,0x8,0xe,0x15,0x20,0x1a,0x2,0x1e,0x7,0x4,0x11,0x5,0x3,
                0x1c,0x22,0x25,0xc,0x24
            };



                // Step1: 重排 arg1
                char[] outPutList = new char[posList.Length];
                for (int i = 0; i < arg1.Length; i++)
                {
                    for (int j = 0; j < posList.Length; j++)
                    {
                        if (posList[j] == i + 1)
                        {
                            outPutList[j] = arg1[i];
                            break;
                        }
                    }
                }
                string arg2 = new string(outPutList);

                // Step2: 异或解密
                StringBuilder arg3 = new StringBuilder();
                for (int i = 0; i < arg2.Length && i < mask.Length; i += 2)
                {
                    int strChar = Convert.ToInt32(arg2.Substring(i, 2), 16);
                    int maskChar = Convert.ToInt32(mask.Substring(i, 2), 16);
                    int xorChar = strChar ^ maskChar;
                    arg3.Append(xorChar.ToString("x2"));
                }

                return (name, arg3.ToString());
            }
            catch(Exception e)
            {
                Debug.Print(e.StackTrace);
                throw;
            }
        }
    }
}

#region 旧版过Waf

//private async Task<string> GetVerifyRedirectUrl(HttpResponseMessage res, CancellationToken token = default)
//{
//    using (res)
//    {
//        //Debug.WriteLine($"PrepareUrl:{url}");  
//        var headers = res.RequestMessage.Headers.Select(x => (k: x.Key, v: string.Join(" ", x.Value))).ToList();
//        //headers.Add(("Cookie", string.Join(";", res.Headers.GetValues("Set-Cookie"))));

//        var (k, v) = ParseBlackVerifyStr(await res.Content.ReadAsStringAsync());

//        headers.Add(("Cookie", $"{k}={v}"));

//        using (var requestMsg =
//            BuildHttpMsg(HttpMethod.Get,
//            res.RequestMessage.RequestUri.ToString(),
//            null, null,
//            headers.ToArray()
//         ))
//        using (var responseMsg = await base.SendAsync(requestMsg, token))
//        {
//            return responseMsg.Headers.Location?.ToString();
//        }
//    }
//}
#endregion