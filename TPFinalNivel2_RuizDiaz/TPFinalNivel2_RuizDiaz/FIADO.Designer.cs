namespace TPFinalNivel2_RuizDiaz
{
    partial class FIADO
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
            this.LblDeudor = new System.Windows.Forms.Label();
            this.BtnFiar = new System.Windows.Forms.Button();
            this.lblDeuda = new System.Windows.Forms.Label();
            this.btnNuevoDeudor = new System.Windows.Forms.Button();
            this.label2 = new System.Windows.Forms.Label();
            this.txtPagaAhora = new System.Windows.Forms.TextBox();
            this.cboNombreDeudor = new System.Windows.Forms.ComboBox();
            this.lblEstadoDeuda = new System.Windows.Forms.Label();
            this.lblSeLleva = new System.Windows.Forms.Label();
            this.dgvSeLleva = new System.Windows.Forms.DataGridView();
            this.lblAviso = new System.Windows.Forms.Label();
            this.lblTotalCompra = new System.Windows.Forms.Label();
            this.lblSeLeSuma = new System.Windows.Forms.Label();
            this.cboPagaCon = new System.Windows.Forms.ComboBox();
            this.lblCon = new System.Windows.Forms.Label();
            ((System.ComponentModel.ISupportInitialize)(this.dgvSeLleva)).BeginInit();
            this.SuspendLayout();
            //
            // LblDeudor
            //
            this.LblDeudor.AutoSize = true;
            this.LblDeudor.Location = new System.Drawing.Point(30, 24);
            this.LblDeudor.Name = "LblDeudor";
            this.LblDeudor.Size = new System.Drawing.Size(104, 13);
            this.LblDeudor.TabIndex = 8;
            this.LblDeudor.Text = "NOMBRE DEUDOR";
            //
            // cboNombreDeudor
            //
            this.cboNombreDeudor.AutoCompleteMode = System.Windows.Forms.AutoCompleteMode.SuggestAppend;
            this.cboNombreDeudor.AutoCompleteSource = System.Windows.Forms.AutoCompleteSource.ListItems;
            this.cboNombreDeudor.FormattingEnabled = true;
            this.cboNombreDeudor.Location = new System.Drawing.Point(230, 18);
            this.cboNombreDeudor.Name = "cboNombreDeudor";
            this.cboNombreDeudor.Size = new System.Drawing.Size(250, 21);
            this.cboNombreDeudor.TabIndex = 0;
            this.cboNombreDeudor.SelectedIndexChanged += new System.EventHandler(this.cboNombreDeudor_SelectedIndexChanged);
            //
            // lblDeuda
            //
            this.lblDeuda.AutoSize = false;
            this.lblDeuda.Location = new System.Drawing.Point(30, 58);
            this.lblDeuda.Name = "lblDeuda";
            this.lblDeuda.Size = new System.Drawing.Size(190, 20);
            this.lblDeuda.TabIndex = 9;
            this.lblDeuda.Text = "DEUDA";
            //
            // lblEstadoDeuda
            //
            this.lblEstadoDeuda.AutoSize = false;
            this.lblEstadoDeuda.Location = new System.Drawing.Point(230, 58);
            this.lblEstadoDeuda.Name = "lblEstadoDeuda";
            this.lblEstadoDeuda.Size = new System.Drawing.Size(250, 20);
            this.lblEstadoDeuda.TabIndex = 10;
            this.lblEstadoDeuda.Text = "ESTADO DE LA DEUDA";
            //
            // lblSeLleva
            //
            this.lblSeLleva.AutoSize = false;
            this.lblSeLleva.Location = new System.Drawing.Point(30, 96);
            this.lblSeLleva.Name = "lblSeLleva";
            this.lblSeLleva.Size = new System.Drawing.Size(580, 20);
            this.lblSeLleva.TabIndex = 11;
            this.lblSeLleva.Text = "SE LLEVA";
            //
            // dgvSeLleva
            //
            this.dgvSeLleva.AllowUserToAddRows = false;
            this.dgvSeLleva.AllowUserToDeleteRows = false;
            this.dgvSeLleva.AllowUserToResizeColumns = false;
            this.dgvSeLleva.AllowUserToResizeRows = false;
            this.dgvSeLleva.ColumnHeadersHeightSizeMode = System.Windows.Forms.DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
            this.dgvSeLleva.ReadOnly = true;
            this.dgvSeLleva.Location = new System.Drawing.Point(30, 120);
            this.dgvSeLleva.MultiSelect = false;
            this.dgvSeLleva.Name = "dgvSeLleva";
            this.dgvSeLleva.RowHeadersVisible = false;
            this.dgvSeLleva.SelectionMode = System.Windows.Forms.DataGridViewSelectionMode.CellSelect;
            this.dgvSeLleva.Size = new System.Drawing.Size(580, 200);
            this.dgvSeLleva.StandardTab = true;
            this.dgvSeLleva.TabIndex = 1;
            //
            // lblAviso
            //
            this.lblAviso.AutoSize = false;
            this.lblAviso.ForeColor = System.Drawing.Color.Red;
            this.lblAviso.Location = new System.Drawing.Point(30, 452);
            this.lblAviso.Name = "lblAviso";
            this.lblAviso.Size = new System.Drawing.Size(580, 18);
            this.lblAviso.TabIndex = 12;
            //
            // lblTotalCompra
            //
            this.lblTotalCompra.AutoSize = false;
            this.lblTotalCompra.Location = new System.Drawing.Point(30, 352);
            this.lblTotalCompra.Name = "lblTotalCompra";
            this.lblTotalCompra.Size = new System.Drawing.Size(580, 20);
            this.lblTotalCompra.TabIndex = 13;
            this.lblTotalCompra.Text = "TOTAL DE LA COMPRA";
            //
            // lblSeLeSuma
            //
            this.lblSeLeSuma.AutoSize = false;
            this.lblSeLeSuma.Location = new System.Drawing.Point(30, 424);
            this.lblSeLeSuma.Name = "lblSeLeSuma";
            this.lblSeLeSuma.Size = new System.Drawing.Size(580, 24);
            this.lblSeLeSuma.TabIndex = 14;
            this.lblSeLeSuma.Text = "SE LE SUMA A LA DEUDA";
            //
            // cboPagaCon
            // 
            this.cboPagaCon.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
            this.cboPagaCon.FormattingEnabled = true;
            this.cboPagaCon.Location = new System.Drawing.Point(410, 388);
            this.cboPagaCon.Name = "cboPagaCon";
            this.cboPagaCon.Size = new System.Drawing.Size(200, 21);
            this.cboPagaCon.TabIndex = 3;
            // 
            // lblCon
            //
            this.lblCon.AutoSize = true;
            this.lblCon.Location = new System.Drawing.Point(374, 394);
            this.lblCon.Name = "lblCon";
            this.lblCon.Size = new System.Drawing.Size(30, 13);
            this.lblCon.TabIndex = 16;
            this.lblCon.Text = "CON";
            //
            // label2
            //
            this.label2.AutoSize = true;
            this.label2.Location = new System.Drawing.Point(30, 394);
            this.label2.Name = "label2";
            this.label2.Size = new System.Drawing.Size(90, 13);
            this.label2.TabIndex = 15;
            this.label2.Text = "PAGA AHORA  $";
            //
            // txtPagaAhora
            //
            this.txtPagaAhora.Location = new System.Drawing.Point(230, 388);
            this.txtPagaAhora.Name = "txtPagaAhora";
            this.txtPagaAhora.Size = new System.Drawing.Size(130, 20);
            this.txtPagaAhora.TabIndex = 2;
            this.txtPagaAhora.TextChanged += new System.EventHandler(this.txtPagaAhora_TextChanged);
            this.txtPagaAhora.KeyDown += new System.Windows.Forms.KeyEventHandler(this.txtPagaAhora_KeyDown);
            //
            // BtnFiar
            //
            this.BtnFiar.Location = new System.Drawing.Point(30, 482);
            this.BtnFiar.Name = "BtnFiar";
            this.BtnFiar.Size = new System.Drawing.Size(120, 34);
            this.BtnFiar.TabIndex = 4;
            this.BtnFiar.Text = "FIAR";
            this.BtnFiar.UseVisualStyleBackColor = true;
            this.BtnFiar.Click += new System.EventHandler(this.BtnFiar_Click);
            //
            // btnNuevoDeudor
            //
            this.btnNuevoDeudor.Location = new System.Drawing.Point(382, 482);
            this.btnNuevoDeudor.Name = "btnNuevoDeudor";
            this.btnNuevoDeudor.Size = new System.Drawing.Size(228, 34);
            this.btnNuevoDeudor.TabIndex = 5;
            this.btnNuevoDeudor.Text = "AGREGAR NUEVO DEUDOR";
            this.btnNuevoDeudor.UseVisualStyleBackColor = true;
            this.btnNuevoDeudor.Click += new System.EventHandler(this.btnNuevoDeudor_Click);
            //
            // FIADO
            //
            this.AutoScaleDimensions = new System.Drawing.SizeF(6F, 13F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            this.ClientSize = new System.Drawing.Size(640, 540);
            this.Controls.Add(this.lblCon);
            this.Controls.Add(this.cboPagaCon);
            this.Controls.Add(this.lblSeLeSuma);
            this.Controls.Add(this.lblTotalCompra);
            this.Controls.Add(this.lblAviso);
            this.Controls.Add(this.dgvSeLleva);
            this.Controls.Add(this.lblSeLleva);
            this.Controls.Add(this.lblEstadoDeuda);
            this.Controls.Add(this.cboNombreDeudor);
            this.Controls.Add(this.txtPagaAhora);
            this.Controls.Add(this.label2);
            this.Controls.Add(this.btnNuevoDeudor);
            this.Controls.Add(this.lblDeuda);
            this.Controls.Add(this.BtnFiar);
            this.Controls.Add(this.LblDeudor);
            this.FormBorderStyle = System.Windows.Forms.FormBorderStyle.FixedSingle;
            this.MaximizeBox = false;
            this.Name = "FIADO";
            this.Text = "Fiar venta";
            this.Load += new System.EventHandler(this.FIADO_Load);
            this.KeyDown += new System.Windows.Forms.KeyEventHandler(this.FIADO_KeyDown);
            ((System.ComponentModel.ISupportInitialize)(this.dgvSeLleva)).EndInit();
            this.ResumeLayout(false);
            this.PerformLayout();

        }

        #endregion

        private System.Windows.Forms.Label LblDeudor;
        private System.Windows.Forms.Button BtnFiar;
        private System.Windows.Forms.Label lblDeuda;
        private System.Windows.Forms.Button btnNuevoDeudor;
        private System.Windows.Forms.Label label2;
        private System.Windows.Forms.TextBox txtPagaAhora;
        private System.Windows.Forms.ComboBox cboNombreDeudor;
        private System.Windows.Forms.Label lblEstadoDeuda;
        private System.Windows.Forms.Label lblSeLleva;
        private System.Windows.Forms.DataGridView dgvSeLleva;
        private System.Windows.Forms.Label lblAviso;
        private System.Windows.Forms.Label lblTotalCompra;
        private System.Windows.Forms.Label lblSeLeSuma;
        private System.Windows.Forms.ComboBox cboPagaCon;
        private System.Windows.Forms.Label lblCon;
    }
}
