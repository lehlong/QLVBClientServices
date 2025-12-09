namespace ClientServices.Forms
{
    partial class SystemInformation
    {
        /// <summary>
        /// Required designer variable.
        /// </summary>
        private System.ComponentModel.IContainer components = null;

        /// <summary>
        /// Clean up any resources being used.
        /// </summary>
        /// <param name="disposing">true if managed resources should be disposed; otherwise, false.</param>
        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
            {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        #region Windows Form Designer generated code

        /// <summary>
        /// Required method for Designer support - do not modify
        /// the contents of this method with the code editor.
        /// </summary>
        private void InitializeComponent()
        {
            System.ComponentModel.ComponentResourceManager resources = new System.ComponentModel.ComponentResourceManager(typeof(SystemInformation));
            label1 = new Label();
            label3 = new Label();
            linkLabel1 = new LinkLabel();
            label4 = new Label();
            label5 = new Label();
            panel1 = new Panel();
            label6 = new Label();
            label7 = new Label();
            pictureBox1 = new PictureBox();
            panel1.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)pictureBox1).BeginInit();
            SuspendLayout();
            // 
            // label1
            // 
            label1.AutoSize = true;
            label1.Font = new Font("Segoe UI", 24F, FontStyle.Bold, GraphicsUnit.Point, 0);
            label1.ForeColor = Color.FromArgb(55, 138, 0);
            label1.Location = new Point(135, 23);
            label1.Name = "label1";
            label1.Size = new Size(325, 45);
            label1.TabIndex = 1;
            label1.Text = "QLVB Client Services";
            // 
            // label3
            // 
            label3.AutoSize = true;
            label3.Location = new Point(143, 95);
            label3.Name = "label3";
            label3.Size = new Size(101, 15);
            label3.TabIndex = 3;
            label3.Text = "Copyright © 2025";
            // 
            // linkLabel1
            // 
            linkLabel1.AutoSize = true;
            linkLabel1.LinkColor = SystemColors.ControlText;
            linkLabel1.Location = new Point(245, 94);
            linkLabel1.Name = "linkLabel1";
            linkLabel1.Size = new Size(113, 15);
            linkLabel1.TabIndex = 4;
            linkLabel1.TabStop = true;
            linkLabel1.Text = "trungtamcnttbca.vn";
            // 
            // label4
            // 
            label4.AutoSize = true;
            label4.Location = new Point(144, 74);
            label4.Name = "label4";
            label4.Size = new Size(95, 15);
            label4.TabIndex = 5;
            label4.Text = "Ngày phát hành:";
            label4.Click += label4_Click;
            // 
            // label5
            // 
            label5.AutoSize = true;
            label5.Location = new Point(145, 66);
            label5.Name = "label5";
            label5.Size = new Size(0, 15);
            label5.TabIndex = 7;
            // 
            // panel1
            // 
            panel1.BackColor = Color.FromArgb(55, 138, 0);
            panel1.Controls.Add(label6);
            panel1.Location = new Point(371, 74);
            panel1.Name = "panel1";
            panel1.Size = new Size(74, 29);
            panel1.TabIndex = 8;
            // 
            // label6
            // 
            label6.AutoSize = true;
            label6.Font = new Font("Segoe UI Semibold", 12F, FontStyle.Bold, GraphicsUnit.Point, 0);
            label6.ForeColor = Color.White;
            label6.Location = new Point(14, 3);
            label6.Name = "label6";
            label6.Size = new Size(50, 21);
            label6.TabIndex = 0;
            label6.Text = "v1.0.0";
            // 
            // label7
            // 
            label7.AutoSize = true;
            label7.Location = new Point(238, 74);
            label7.Name = "label7";
            label7.Size = new Size(65, 15);
            label7.TabIndex = 9;
            label7.Text = "30/10/2025";
            // 
            // pictureBox1
            // 
            pictureBox1.Image = (Image)resources.GetObject("pictureBox1.Image");
            pictureBox1.Location = new Point(24, 18);
            pictureBox1.Name = "pictureBox1";
            pictureBox1.Size = new Size(104, 103);
            pictureBox1.SizeMode = PictureBoxSizeMode.StretchImage;
            pictureBox1.TabIndex = 10;
            pictureBox1.TabStop = false;
            // 
            // SystemInformation
            // 
            AutoScaleDimensions = new SizeF(7F, 15F);
            AutoScaleMode = AutoScaleMode.Font;
            BackColor = SystemColors.ButtonHighlight;
            ClientSize = new Size(494, 142);
            Controls.Add(pictureBox1);
            Controls.Add(label7);
            Controls.Add(panel1);
            Controls.Add(label5);
            Controls.Add(label4);
            Controls.Add(linkLabel1);
            Controls.Add(label3);
            Controls.Add(label1);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            Icon = (Icon)resources.GetObject("$this.Icon");
            MaximizeBox = false;
            Name = "SystemInformation";
            StartPosition = FormStartPosition.CenterScreen;
            Text = "QLVB Client Services";
            panel1.ResumeLayout(false);
            panel1.PerformLayout();
            ((System.ComponentModel.ISupportInitialize)pictureBox1).EndInit();
            ResumeLayout(false);
            PerformLayout();
        }

        #endregion
        private Label label1;
        private Label label3;
        private LinkLabel linkLabel1;
        private Label label4;
        private Label label5;
        private Panel panel1;
        private Label label6;
        private Label label7;
        private PictureBox pictureBox1;
    }
}