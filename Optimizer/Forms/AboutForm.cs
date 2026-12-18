using System;
using System.Diagnostics;
using System.Windows.Forms;

namespace Optimizer {
    public sealed partial class AboutForm : Form {
        public AboutForm()
        {
            InitializeComponent();
            OptionsHelper.ApplyTheme(this);

            LogoArt.Apply(pictureBox1);
        }

        private void About_Load(object sender, EventArgs e)
        {
            t1.Interval = 50;
            t2.Interval = 50;

            t1.Start();
        }

        private void t1_Tick(object sender, EventArgs e)
        {
            string[] frames = {
                "", "A", "AI", "AIO", "AIO ", "AIO T", "AIO To", "AIO Too", "AIO Tool", "AIO Tools", "AIO Tools ", "AIO Tools I", "AIO Tools IT", "AIO Tools IT ", "AIO Tools IT H", "AIO Tools IT He", "AIO Tools IT Hel", "AIO Tools IT Help", "AIO Tools IT Helpd", "AIO Tools IT Helpdes", "AIO Tools IT Helpdesk"
            };

            int index = Array.IndexOf(frames, l1.Text);
            if (index >= 0 && index < frames.Length - 1)
            {
                l1.Text = frames[index + 1];
            }
            else if (index == frames.Length - 1)
            {
                t1.Stop();
                t2.Start();
            }
        }

        private void t2_Tick(object sender, EventArgs e)
        {
            string[] frames = {
                "", "N", "Ng", "Ngu", "Nguy", "Nguye", "Nguyen", "Nguyen ", "Nguyen T", "Nguyen Th", "Nguyen The", "Nguyen The ", "Nguyen The P", "Nguyen The Ph", "Nguyen The Phu", "Nguyen The Phuo", "Nguyen The Phuong", "Nguyen The Phuong ©"
            };

            int index = Array.IndexOf(frames, l2.Text);
            if (index >= 0 && index < frames.Length - 1)
            {
                l2.Text = frames[index + 1];
            }
            else if (index == frames.Length - 1)
            {
                t2.Stop();
            }
        }

        private void l2_LinkClicked(object sender, LinkLabelLinkClickedEventArgs e)
        {
            Process.Start(Constants.GITHUB_REPO);
        }
    }
}