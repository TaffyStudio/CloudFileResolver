using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace LanzousDownload
{
    public partial class Main_Form : Form
    {

        Stopwatch sw = new System.Diagnostics.Stopwatch();
        public Main_Form()
        { 
            InitializeComponent();
        }


        private void Submit_button_Click(object sender, EventArgs e)
        {

            Submit_button.Enabled = false;
            Submit_button.Text = "获取中";
            toolStripStatusLabel1.Text = "正在获取...";
            Task.Run(async() =>
            {
                try
                { 
                    sw.Restart();
                    //return (await LanzousHelper.GetDirectUrl(ShareId_textBox.Text));
                    //return (await LanzousHelper.GetMobileDirectUrl(ShareId_textBox.Text)).content;
                    return (await LanzousHelper.GetPCDirectUrl(ShareId_textBox.Text)).content;
                }
                catch(Exception ex)
                {
#if !DEBUG
                    return "出现错误:"+ex.Message;
#else
                    throw;
#endif
                }
            }).ContinueWith((t) =>
            {
                sw.Stop();
                this.Invoke((MethodInvoker)delegate
                { 
                    toolStripStatusLabel1.Text = $"耗时:{sw.ElapsedMilliseconds}ms";
                    Result_textBox.Text = t.Result;
                    Submit_button.Enabled = true;
                    Submit_button.Text = "获取直链";
                });
            });
        }
    }
}
