using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace LanzousDownload
{
    static class Program
    {
        /// <summary>
        /// 应用程序的主入口点。
        /// </summary>
        [STAThread]
        static void Main()
        {
            //Application.EnableVisualStyles();
            //Application.SetCompatibleTextRenderingDefault(false);
            //Application.Run(new Main_Form());

            Debug.Print($"directUrl:{LanzousHelper.GetPCDirectUrl("ihM5v458ya1i", "73rb").Result}");
            //Debug.Print($"directUrl:{LanzousHelper.GetDirectUrl("ikPoh455egxi").Result}");
            //Debug.Print($"phpdisk_info:{LanzousHelper.GetPhpdisk_info("18886467783", "1314520").Result}");
            //var tasks = Enumerable.Range(0,1024).Select(_ => Task.Run(loop)).ToArray();
            //Task.WaitAll(tasks); 

            //Debug.WriteLine(fetch().Result);
        }
        
        static int c = 0;
        static object locker = new object(); 
        static async Task<string> fetch()
        { 
            //var r = await LanzousHelper.GetDirectUrl("iF7A435kfogj"); 
            //var r = await LanzousHelper.GetDirectUrl("iF7A435kfogj"); 
            var r = await LanzousHelper.GetMobileDirectUrl("ix7IZ113ugif"); 
            return r.content;
        }
        static async Task loop()
        {
            while (true)
            {
                if((await fetch())?.StartsWith("http")==true)
                {
                    increase();
                }
            }
        }

        static void increase()
        {
            lock(locker) 
            {
                Debug.WriteLine($"Count:{++c}");
            }
        }
    }
}
