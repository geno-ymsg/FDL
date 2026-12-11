namespace FDL
{
    partial class MainFrm
    {
        /// <summary>
        ///  Required designer variable.
        /// </summary>
        private System.ComponentModel.IContainer components = null;

        /// <summary>
        ///  Clean up any resources being used.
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
        ///  Required method for Designer support - do not modify
        ///  the contents of this method with the code editor.
        /// </summary>
        private void InitializeComponent()
        {
            btnsrc = new Button();
            lblstat = new Label();
            lstvsrc = new ListView();
            columnHeader1 = new ColumnHeader();
            SuspendLayout();
            // 
            // btnsrc
            // 
            btnsrc.Location = new Point(374, 167);
            btnsrc.Name = "btnsrc";
            btnsrc.Size = new Size(31, 19);
            btnsrc.TabIndex = 0;
            btnsrc.Text = "///";
            btnsrc.UseVisualStyleBackColor = true;
            btnsrc.Click += btnsrc_Click;
            // 
            // lblstat
            // 
            lblstat.AutoSize = true;
            lblstat.Location = new Point(12, 167);
            lblstat.Name = "lblstat";
            lblstat.Size = new Size(39, 19);
            lblstat.TabIndex = 1;
            lblstat.Text = "Stats";
            // 
            // lstvsrc
            // 
            lstvsrc.Columns.AddRange(new ColumnHeader[] { columnHeader1 });
            lstvsrc.FullRowSelect = true;
            lstvsrc.Location = new Point(12, 12);
            lstvsrc.Name = "lstvsrc";
            lstvsrc.Size = new Size(393, 149);
            lstvsrc.TabIndex = 2;
            lstvsrc.UseCompatibleStateImageBehavior = false;
            lstvsrc.View = View.Details;
            // 
            // columnHeader1
            // 
            columnHeader1.Text = "Path";
            columnHeader1.Width = 300;
            // 
            // MainFrm
            // 
            AutoScaleDimensions = new SizeF(9F, 19F);
            AutoScaleMode = AutoScaleMode.Font;
            ClientSize = new Size(420, 206);
            Controls.Add(lstvsrc);
            Controls.Add(lblstat);
            Controls.Add(btnsrc);
            Font = new Font("Times New Roman", 12F, FontStyle.Regular, GraphicsUnit.Point, 0);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            Margin = new Padding(4);
            Name = "MainFrm";
            StartPosition = FormStartPosition.CenterScreen;
            Text = "FDL";
            ResumeLayout(false);
            PerformLayout();
        }

        #endregion

        private Button btnsrc;
        private Label lblstat;
        private ListView lstvsrc;
        private ColumnHeader columnHeader1;
    }
}
