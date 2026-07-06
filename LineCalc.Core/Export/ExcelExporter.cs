using ClosedXML.Excel;
using LineCalc.Core.Calculators;
using LineCalc.Core.Models;

namespace LineCalc.Core.Export
{
    public class ExcelExporter
    {
        public void ExportarLinea(string rutaArchivo, ResultadoLinea resultadoLinea, List<Transformador> transformadores)
        {
            using var wb = new XLWorkbook();

            var wsTramos = wb.Worksheets.Add("Caída de Tensión");
            wsTramos.Cell(1, 1).Value = "Desde (km)";
            wsTramos.Cell(1, 2).Value = "Hasta (km)";
            wsTramos.Cell(1, 3).Value = "Corriente (A)";
            wsTramos.Cell(1, 4).Value = "ΔV (V)";
            wsTramos.Range(1, 1, 1, 4).Style.Font.Bold = true;

            int fila = 2;
            foreach (var t in resultadoLinea.Tramos)
            {
                wsTramos.Cell(fila, 1).Value = t.DesdeKm;
                wsTramos.Cell(fila, 2).Value = t.HastaKm;
                wsTramos.Cell(fila, 3).Value = t.CorrienteA;
                wsTramos.Cell(fila, 4).Value = t.CaidaTensionV;
                fila++;
            }
            wsTramos.Cell(fila + 1, 1).Value = "ΔV total (V)";
            wsTramos.Cell(fila + 1, 2).Value = resultadoLinea.CaidaTensionTotalV;
            wsTramos.Cell(fila + 2, 1).Value = "ΔV %";
            wsTramos.Cell(fila + 2, 2).Value = resultadoLinea.CaidaTensionPorcentual;
            wsTramos.Columns().AdjustToContents();

            var wsTrafos = wb.Worksheets.Add("Transformadores");
            wsTrafos.Cell(1, 1).Value = "ID";
            wsTrafos.Cell(1, 2).Value = "Distancia (km)";
            wsTrafos.Cell(1, 3).Value = "Usuarios";
            wsTrafos.Cell(1, 4).Value = "kVA calculado";
            wsTrafos.Cell(1, 5).Value = "kVA normalizado";
            wsTrafos.Range(1, 1, 1, 5).Style.Font.Bold = true;

            fila = 2;
            foreach (var t in transformadores)
            {
                wsTrafos.Cell(fila, 1).Value = t.Id;
                wsTrafos.Cell(fila, 2).Value = t.DistanciaKm;
                wsTrafos.Cell(fila, 3).Value = t.Usuarios.Count;
                wsTrafos.Cell(fila, 4).Value = t.PotenciaCalculadaKva();
                wsTrafos.Cell(fila, 5).Value = t.PotenciaNormalizadaKva();
                fila++;
            }
            wsTrafos.Columns().AdjustToContents();

            wb.SaveAs(rutaArchivo);
        }

        /// <summary>Exporta todas las secciones de cálculo del proyecto a un libro con varias hojas.</summary>
        public void ExportarProyectoCompleto(string rutaArchivo, ResultadosProyecto r)
        {
            using var wb = new XLWorkbook();

            // Hoja resumen / datos
            var wsDatos = wb.Worksheets.Add("Proyecto");
            var d = r.Proyecto.Datos;
            var pares = new (string, string)[]
            {
                ("Proyecto", d.Nombre), ("Cliente", d.Cliente), ("Obra", d.Obra), ("Localidad", d.Localidad),
                ("Proyectista", d.Proyectista), ("Matrícula", d.Matricula), ("Fecha", d.Fecha.ToShortDateString()),
                ("Tensión (kV)", (r.Proyecto.TensionLineaV / 1000).ToString("F1")),
                ("Longitud (km)", r.LongitudTotalKm.ToString("F2")),
                ("Conductor", r.Conductor.Nombre),
                ("Pot. CC red (MVA)", r.Proyecto.PotenciaCcRedMva.ToString()),
                ("Recomendado", r.Recomendado?.Conductor.Nombre ?? "—"),
            };
            for (int i = 0; i < pares.Length; i++)
            {
                wsDatos.Cell(i + 1, 1).Value = pares[i].Item1;
                wsDatos.Cell(i + 1, 1).Style.Font.Bold = true;
                wsDatos.Cell(i + 1, 2).Value = pares[i].Item2;
            }
            wsDatos.Columns().AdjustToContents();

            // Caída de tensión
            var wsC = wb.Worksheets.Add("Caída de Tensión");
            Encabezado(wsC, "Desde (km)", "Hasta (km)", "Corriente (A)", "ΔV (V)");
            int f = 2;
            foreach (var t in r.CaidaTension.Tramos)
            { wsC.Cell(f, 1).Value = t.DesdeKm; wsC.Cell(f, 2).Value = t.HastaKm; wsC.Cell(f, 3).Value = t.CorrienteA; wsC.Cell(f, 4).Value = t.CaidaTensionV; f++; }
            wsC.Cell(f + 1, 1).Value = "ΔV total (V)"; wsC.Cell(f + 1, 2).Value = r.CaidaTension.CaidaTensionTotalV;
            wsC.Cell(f + 2, 1).Value = "ΔV %"; wsC.Cell(f + 2, 2).Value = r.CaidaTension.CaidaTensionPorcentual;
            wsC.Columns().AdjustToContents();

            // Transformadores (con ZET y tipo de subestación)
            var wsT = wb.Worksheets.Add("Transformadores");
            Encabezado(wsT, "ID", "ZET", "Subestación", "Distancia (km)", "Usuarios", "kVA calculado", "kVA normalizado");
            f = 2;
            foreach (var t in r.Proyecto.Transformadores)
            {
                wsT.Cell(f, 1).Value = t.Id;
                wsT.Cell(f, 2).Value = t.Zet;
                wsT.Cell(f, 3).Value = t.TipoSubestacion.ToString();
                wsT.Cell(f, 4).Value = t.DistanciaKm;
                wsT.Cell(f, 5).Value = t.Usuarios.Count;
                wsT.Cell(f, 6).Value = t.PotenciaCalculadaKva();
                wsT.Cell(f, 7).Value = t.PotenciaNormalizadaKva();
                f++;
            }
            wsT.Columns().AdjustToContents();

            // Cortocircuito
            var wsCc = wb.Worksheets.Add("Cortocircuito");
            Encabezado(wsCc, "Punto (km)", "Icc 3φ (kA)", "Icc 1φ (kA)", "Z total (Ω)");
            f = 2;
            foreach (var c in r.Cortocircuito)
            { wsCc.Cell(f, 1).Value = c.DistanciaKm; wsCc.Cell(f, 2).Value = c.CorrienteTrifasicaKa; wsCc.Cell(f, 3).Value = c.CorrienteMonofasicaKa; wsCc.Cell(f, 4).Value = c.ImpedanciaTotalOhm; f++; }
            wsCc.Columns().AdjustToContents();

            // Protecciones
            var wsP = wb.Worksheets.Add("Protecciones");
            Encabezado(wsP, "Trafo", "I nom (A)", "Fusible (K)", "Inrush OK", "Sensib. OK");
            f = 2;
            foreach (var p in r.Protecciones)
            { wsP.Cell(f, 1).Value = p.TransformadorId; wsP.Cell(f, 2).Value = p.CorrienteNominalA; wsP.Cell(f, 3).Value = p.FusibleSeleccionadoA; wsP.Cell(f, 4).Value = p.CubreInrush ? "Sí" : "No"; wsP.Cell(f, 5).Value = p.CumpleSensibilidad ? "Sí" : "No"; f++; }
            wsP.Columns().AdjustToContents();

            // Cálculo mecánico
            var wsM = wb.Worksheets.Add("Mecánico");
            Encabezado(wsM, "Hipótesis", "σ (kg/mm²)", "T horiz. (kg)", "Flecha (m)", "Admisible");
            f = 2;
            foreach (var e in r.CambioEstado)
            { wsM.Cell(f, 1).Value = e.Estado.Nombre; wsM.Cell(f, 2).Value = e.TensionKgMm2; wsM.Cell(f, 3).Value = e.TensionHorizontalKg; wsM.Cell(f, 4).Value = e.FlechaM; wsM.Cell(f, 5).Value = e.CumpleTensionAdmisible ? "Sí" : "No"; f++; }
            wsM.Columns().AdjustToContents();

            // Sección económica
            var wsS = wb.Worksheets.Add("Sección Económica");
            Encabezado(wsS, "Conductor", "Sección mm²", "ΔV %", "Ampacidad", "Apto", "Pérdidas $/año");
            f = 2;
            foreach (var e in r.SeccionEconomica)
            { wsS.Cell(f, 1).Value = e.Conductor.Nombre; wsS.Cell(f, 2).Value = e.Conductor.SeccionMm2; wsS.Cell(f, 3).Value = e.CaidaTensionPorcentual; wsS.Cell(f, 4).Value = e.CumpleAmpacidad ? "Sí" : "No"; wsS.Cell(f, 5).Value = e.Apto ? "Sí" : "No"; wsS.Cell(f, 6).Value = e.CostoPerdidasAnual; f++; }
            wsS.Columns().AdjustToContents();

            // Cómputo y presupuesto
            var pre = r.Presupuesto;
            if (pre.Items.Count > 0)
            {
                var wsB = wb.Worksheets.Add("Presupuesto");
                wsB.Cell(1, 1).Value = $"Lista de precios: {pre.FechaLista.ToShortDateString()} — Moneda: {pre.Moneda}";
                wsB.Cell(1, 1).Style.Font.Italic = true;
                EncabezadoEnFila(wsB, 2, "Código", "Descripción", "Rubro", "Unidad", "Cantidad", "P. Unitario", "Subtotal");
                f = 3;
                foreach (var it in pre.Items.OrderBy(i => i.Rubro))
                {
                    wsB.Cell(f, 1).Value = it.Codigo;
                    wsB.Cell(f, 2).Value = it.Descripcion;
                    wsB.Cell(f, 3).Value = it.Rubro.ToString();
                    wsB.Cell(f, 4).Value = it.Unidad;
                    wsB.Cell(f, 5).Value = it.Cantidad;
                    wsB.Cell(f, 6).Value = it.PrecioUnitario;
                    wsB.Cell(f, 7).Value = it.Subtotal;
                    f++;
                }
                f++;
                void Tot(string k, double v, bool bold = false)
                {
                    wsB.Cell(f, 6).Value = k; wsB.Cell(f, 6).Style.Font.Bold = bold;
                    wsB.Cell(f, 7).Value = v; wsB.Cell(f, 7).Style.Font.Bold = bold;
                    f++;
                }
                Tot("Costo directo", pre.CostoDirecto);
                Tot($"Gastos generales ({pre.GastosGeneralesPorc}%)", pre.GastosGenerales);
                Tot($"Beneficio ({pre.BeneficioPorc}%)", pre.Beneficio);
                Tot("Subtotal neto", pre.SubtotalNeto);
                Tot($"IVA ({pre.IvaPorc}%)", pre.Iva);
                Tot("TOTAL", pre.Total, bold: true);
                wsB.Columns().AdjustToContents();

                // Análisis de precios unitarios (una tabla por ítem con APU)
                var conApu = pre.Items.Where(i => i.Apu.Count > 0).ToList();
                if (conApu.Count > 0)
                {
                    var wsA = wb.Worksheets.Add("APU");
                    int fa = 1;
                    foreach (var it in conApu)
                    {
                        wsA.Cell(fa, 1).Value = $"{it.Codigo} — {it.Descripcion} ({pre.Moneda}{it.PrecioUnitario:N2}/{it.Unidad})";
                        wsA.Cell(fa, 1).Style.Font.Bold = true;
                        fa++;
                        EncabezadoEnFila(wsA, fa, "Insumo", "Tipo", "Unidad", "Cantidad", "P. Unitario", "Rendimiento", "Costo");
                        fa++;
                        foreach (var c in it.Apu)
                        {
                            wsA.Cell(fa, 1).Value = c.Descripcion;
                            wsA.Cell(fa, 2).Value = c.Tipo.ToString();
                            wsA.Cell(fa, 3).Value = c.Unidad;
                            wsA.Cell(fa, 4).Value = c.Cantidad;
                            wsA.Cell(fa, 5).Value = c.PrecioUnitario;
                            wsA.Cell(fa, 6).Value = c.Rendimiento;
                            wsA.Cell(fa, 7).Value = c.Costo;
                            fa++;
                        }
                        fa++; // fila en blanco entre ítems
                    }
                    wsA.Columns().AdjustToContents();
                }
            }

            wb.SaveAs(rutaArchivo);
        }

        private static void Encabezado(IXLWorksheet ws, params string[] textos)
            => EncabezadoEnFila(ws, 1, textos);

        private static void EncabezadoEnFila(IXLWorksheet ws, int fila, params string[] textos)
        {
            for (int i = 0; i < textos.Length; i++) ws.Cell(fila, i + 1).Value = textos[i];
            ws.Range(fila, 1, fila, textos.Length).Style.Font.Bold = true;
        }

        public void ExportarVanos(string rutaArchivo, List<ResultadoVano> vanos)
        {
            using var wb = new XLWorkbook();
            var ws = wb.Worksheets.Add("Vanos y Flechas");
            ws.Cell(1, 1).Value = "Soporte Inicio";
            ws.Cell(1, 2).Value = "Soporte Fin";
            ws.Cell(1, 3).Value = "Longitud (m)";
            ws.Cell(1, 4).Value = "Flecha (m)";
            ws.Cell(1, 5).Value = "Tensión Horiz. (kg)";
            ws.Cell(1, 6).Value = "Cumple Dist. Mínima";
            ws.Range(1, 1, 1, 6).Style.Font.Bold = true;

            int fila = 2;
            foreach (var v in vanos)
            {
                ws.Cell(fila, 1).Value = v.Vano.IdSoporteInicio;
                ws.Cell(fila, 2).Value = v.Vano.IdSoporteFin;
                ws.Cell(fila, 3).Value = v.Vano.LongitudM;
                ws.Cell(fila, 4).Value = v.FlechaM;
                ws.Cell(fila, 5).Value = v.TensionHorizontalKg;
                ws.Cell(fila, 6).Value = v.CumpleDistanciaMinima ? "Sí" : "No";
                fila++;
            }
            ws.Columns().AdjustToContents();
            wb.SaveAs(rutaArchivo);
        }
    }
}
