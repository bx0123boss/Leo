using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace JaegerSoft
{
    public partial class frmTipoVentaDetalles : frmBase
    {
        public String usuario = "";
        public frmTipoVentaDetalles()
        {
            InitializeComponent();
        }

        private void button1_Click(object sender, EventArgs e)
        {
            bool abierto = false;
            foreach (Form frm in Application.OpenForms)
            {
                if (frm.GetType() == typeof(frmReporteVentas))
                {
                    MessageBox.Show("Ya existe un modulo de reporte de ventas abierto", "Alto!", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    abierto = true;
                }
            }
            if (abierto)
            {

            }
            else
            {
                frmReporteVentas REPORTE = new frmReporteVentas();
                //REPORTE.ConsultaVentasB = true;
                REPORTE.usuario = usuario;
                REPORTE.Show();
                this.Close();
            } 

        }

        private void button2_Click(object sender, EventArgs e)
        {
            bool abierto = false;
            foreach (Form frm in Application.OpenForms)
            {
                if (frm.GetType() == typeof(frmReporteVentasCredito))
                {
                    MessageBox.Show("Ya existe un modulo de reporte de ventas a credito abierto", "Alto!", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    abierto = true;
                }
            }
            if (abierto)
            {

            }
            else
            {
                frmReporteVentasCredito repor = new frmReporteVentasCredito();
                repor.usuario = usuario;
                repor.Show();
                this.Close();
            } 

        }

        private void frmTipoVentaDetalles_Load(object sender, EventArgs e)
        {
            EstilizarBotonPrimario(button1);
            EstilizarBotonPrimario(button3);
            EstilizarBotonPrimario(button5);
            EstilizarBotonAdvertencia(button2);
            EstilizarBotonAdvertencia(button4);
            EstilizarBotonAdvertencia(button6);
            EstilizarBotonAdvertencia(button7);
            EstilizarBotonAdvertencia(button8);
            EstilizarBotonAdvertencia(button9);
            EstilizarBotonAdvertencia(button10);
            EstilizarBotonPrimario(btnCliente360);
        }

        private void btnCliente360_Click(object sender, EventArgs e)
        {
            var frm = new frmCliente360();
            frm.usuario = usuario;
            frm.Show();
        }

        private void button4_Click(object sender, EventArgs e)
        {
            bool abierto = false;
            foreach (Form frm in Application.OpenForms)
            {
                if (frm.GetType() == typeof(frmReporteVentasCredito))
                {
                    MessageBox.Show("Ya existe un modulo de reporte de ventas a credito abierto", "Alto!", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    abierto = true;
                }
            }
            if (abierto)
            {

            }
            else
            {
                frmVentasDiariasVendedor ven = new frmVentasDiariasVendedor();
                ven.Show();
                this.Close();
            } 
        }

        private void button3_Click(object sender, EventArgs e)
        {
            bool abierto = false;
            foreach (Form frm in Application.OpenForms)
            {
                if (frm.GetType() == typeof(frmReporteVentasCredito))
                {
                    MessageBox.Show("Ya existe un modulo de reporte de ventas a credito abierto", "Alto!", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    abierto = true;
                }
            }
            if (abierto)
            {

            }
            else
            {
                frmVentasVendedorFechas fech = new frmVentasVendedorFechas();
                fech.Show();
                this.Close();
            } 

            
        }

        private void button5_Click(object sender, EventArgs e)
        {
            frmVentasPorProducto veta = new frmVentasPorProducto();
            veta.Show();
            this.Close();
        }

        private void button6_Click(object sender, EventArgs e)
        {
            frmProductoMasVendido mas = new frmProductoMasVendido();
            mas.Show();
            this.Close();
        }

        private void button7_Click(object sender, EventArgs e)
        {
            frmCortePorFechas fch = new frmCortePorFechas();
            fch.Show();
            this.Close();
        }

        private void button8_Click(object sender, EventArgs e)
        {
            frmConsultaVentasCategoria cat = new frmConsultaVentasCategoria();
            cat.Show();
            this.Close();
        }

        private void button9_Click(object sender, EventArgs e)
        {
            bool abierto = false;
            foreach (Form frm in Application.OpenForms)
            {
                if (frm.GetType() == typeof(frmProductosSinMovimiento))
                {
                    MessageBox.Show("Ya existe un módulo de productos sin movimiento abierto", "Alto!", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    abierto = true;
                    break;
                }
            }
            if (!abierto)
            {
                frmProductosSinMovimiento reporte = new frmProductosSinMovimiento();
                reporte.usuario = usuario;
                reporte.Show();
                this.Close();
            }
        }

        private void button10_Click(object sender, EventArgs e)
        {
            bool abierto = false;
            foreach (Form frm in Application.OpenForms)
            {
                if (frm.GetType() == typeof(frmRendimientoCajeros))
                {
                    MessageBox.Show("Ya existe un módulo de rendimiento por cajero abierto", "Alto!", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    abierto = true;
                    break;
                }
            }
            if (!abierto)
            {
                frmRendimientoCajeros reporte = new frmRendimientoCajeros();
                reporte.usuario = usuario;
                reporte.Show();
                this.Close();
            }
        }
    }
}
