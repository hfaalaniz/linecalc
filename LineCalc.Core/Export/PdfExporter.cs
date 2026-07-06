using LineCalc.Core.Calculators;
using LineCalc.Core.Models;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace LineCalc.Core.Export
{
    public class PdfExporter
    {
        public PdfExporter()
        {
            QuestPDF.Settings.License = LicenseType.Community;
        }

        // ============================================================
        // Memoria técnica completa (con todas las secciones de cálculo)
        // ============================================================
        public void ExportarMemoriaCompleta(string rutaArchivo, ResultadosProyecto r)
        {
            var d = r.Proyecto.Datos;

            Document.Create(container =>
            {
                container.Page(page =>
                {
                    page.Size(PageSizes.A4);
                    page.Margin(2, Unit.Centimetre);
                    page.DefaultTextStyle(x => x.FontSize(10));

                    page.Header().Column(h =>
                    {
                        h.Item().Text("MEMORIA TÉCNICA DESCRIPTIVA").FontSize(18).Bold().AlignCenter();
                        h.Item().Text(string.IsNullOrWhiteSpace(d.Obra) ? "Línea de distribución MT/BT" : d.Obra)
                            .FontSize(13).AlignCenter().FontColor(Colors.Grey.Darken1);
                        h.Item().PaddingTop(4).LineHorizontal(1).LineColor(Colors.Grey.Medium);
                    });

                    page.Content().PaddingVertical(12).Column(col =>
                    {
                        col.Spacing(14);

                        // ---- Datos del proyecto ----
                        Seccion(col, "1. Datos del proyecto");
                        col.Item().Table(t =>
                        {
                            t.ColumnsDefinition(c => { c.ConstantColumn(120); c.RelativeColumn(); c.ConstantColumn(120); c.RelativeColumn(); });
                            void Par(string k, string v) { t.Cell().Text(k).SemiBold(); t.Cell().Text(v); }
                            Par("Proyecto:", d.Nombre);
                            Par("Fecha:", d.Fecha.ToShortDateString());
                            Par("Cliente:", d.Cliente);
                            Par("Localidad:", d.Localidad);
                            Par("Proyectista:", d.Proyectista);
                            Par("Matrícula:", d.Matricula);
                        });
                        if (!string.IsNullOrWhiteSpace(d.Observaciones))
                            col.Item().PaddingTop(4).Text($"Observaciones: {d.Observaciones}").Italic();

                        // ---- Parámetros de la línea ----
                        Seccion(col, "2. Parámetros generales de la línea");
                        col.Item().Text(txt =>
                        {
                            txt.Span("Tensión nominal: ").SemiBold(); txt.Line($"{r.Proyecto.TensionLineaV / 1000:F1} kV");
                            txt.Span("Longitud total: ").SemiBold(); txt.Line($"{r.LongitudTotalKm:F2} km");
                            txt.Span("Conductor: ").SemiBold(); txt.Line($"{r.Conductor.Nombre}  (R={r.Conductor.ResistenciaOhmKm} Ω/km, X={r.Conductor.ReactanciaOhmKm} Ω/km, I_adm={r.Conductor.CorrienteAdmisibleA} A)");
                            txt.Span("Potencia de cortocircuito de la red: ").SemiBold(); txt.Line($"{r.Proyecto.PotenciaCcRedMva} MVA");
                            txt.Span("Zona climática (AEA 95301): ").SemiBold(); txt.Line($"{r.Zona}");
                        });

                        // ---- Transformadores y demanda ----
                        Seccion(col, "3. Transformadores y demanda");
                        col.Item().Table(t =>
                        {
                            Cols(t, 7);
                            Encabezado(t, "ID", "ZET", "Subestación", "Dist. (km)", "Usuarios", "kVA calc.", "kVA norm.");
                            foreach (var tr in r.Proyecto.Transformadores)
                                Fila(t, tr.Id, string.IsNullOrWhiteSpace(tr.Zet) ? "—" : tr.Zet, tr.TipoSubestacion.ToString(),
                                    tr.DistanciaKm.ToString("F1"), tr.Usuarios.Count.ToString(),
                                    tr.PotenciaCalculadaKva().ToString("F1"), tr.PotenciaNormalizadaKva().ToString("F0"));
                        });

                        // ---- Caída de tensión ----
                        Seccion(col, "4. Cálculo de caída de tensión");
                        col.Item().Table(t =>
                        {
                            Cols(t, 3);
                            Encabezado(t, "Tramo (km)", "Corriente (A)", "ΔV (V)");
                            foreach (var tr in r.CaidaTension.Tramos)
                                Fila(t, $"{tr.DesdeKm}-{tr.HastaKm}", tr.CorrienteA.ToString("F2"), tr.CaidaTensionV.ToString("F2"));
                        });
                        col.Item().Text($"ΔV total = {r.CaidaTension.CaidaTensionTotalV:F2} V " +
                                        $"({r.CaidaTension.CaidaTensionPorcentual:F3} %) — Cumple normativa (<5%): " +
                                        $"{(r.CaidaTension.CumpleNormativa ? "SÍ" : "NO")}").Bold();

                        // ---- Cortocircuito ----
                        Seccion(col, "5. Corrientes de cortocircuito");
                        col.Item().Table(t =>
                        {
                            Cols(t, 4);
                            Encabezado(t, "Punto (km)", "Icc 3φ (kA)", "Icc 1φ (kA)", "Z total (Ω)");
                            foreach (var cc in r.Cortocircuito)
                                Fila(t, cc.DistanciaKm.ToString("F1"), cc.CorrienteTrifasicaKa.ToString("F2"),
                                    cc.CorrienteMonofasicaKa.ToString("F2"), cc.ImpedanciaTotalOhm.ToString("F3"));
                        });

                        // ---- Protecciones ----
                        Seccion(col, "6. Selección de protecciones (fusibles tipo K)");
                        col.Item().Table(t =>
                        {
                            Cols(t, 5);
                            Encabezado(t, "Trafo", "I nom (A)", "Fusible (K)", "Inrush OK", "Sensib. OK");
                            foreach (var p in r.Protecciones)
                                Fila(t, p.TransformadorId, p.CorrienteNominalA.ToString("F1"),
                                    p.FusibleSeleccionadoA.ToString("F0"), p.CubreInrush ? "Sí" : "No", p.CumpleSensibilidad ? "Sí" : "No");
                        });

                        // ---- Cálculo mecánico ----
                        Seccion(col, "7. Cálculo mecánico — ecuación de cambio de estado");
                        col.Item().Text($"Vano regla: {r.VanoReglaM:F0} m — Tensión de tendido: {r.TensionTendidoKgMm2:F1} kg/mm²").Italic();
                        col.Item().PaddingTop(4).Table(t =>
                        {
                            Cols(t, 5);
                            Encabezado(t, "Hipótesis", "σ (kg/mm²)", "T horiz. (kg)", "Flecha (m)", "Admisible");
                            foreach (var e in r.CambioEstado)
                                Fila(t, e.Estado.Nombre, e.TensionKgMm2.ToString("F2"), e.TensionHorizontalKg.ToString("F1"),
                                    e.FlechaM.ToString("F2"), e.CumpleTensionAdmisible ? "Sí" : "No");
                        });

                        // ---- Sección económica ----
                        Seccion(col, "8. Selección de conductor (sección económica)");
                        col.Item().Table(t =>
                        {
                            Cols(t, 6);
                            Encabezado(t, "Conductor", "Secc. mm²", "ΔV %", "Ampacidad", "Apto", "Pérdidas $/año");
                            foreach (var e in r.SeccionEconomica)
                                Fila(t, e.Conductor.Nombre, e.Conductor.SeccionMm2.ToString("F1"),
                                    e.CaidaTensionPorcentual.ToString("F2"), e.CumpleAmpacidad ? "Sí" : "No",
                                    e.Apto ? "Sí" : "No", e.CostoPerdidasAnual.ToString("F0"));
                        });
                        col.Item().Text($"Pérdidas del conductor adoptado: {r.Perdidas.PerdidaPotenciaKw:F3} kW pico | " +
                                        $"{r.Perdidas.PerdidaEnergiaKwhAnio:F0} kWh/año | ${r.Perdidas.CostoAnual:F0}/año").SemiBold();
                        col.Item().Text($"Conductor recomendado: {r.Recomendado?.Conductor.Nombre ?? "ninguno cumple los criterios"}").Bold();

                        // ---- Cómputo y presupuesto ----
                        var pre = r.Presupuesto;
                        if (pre.Items.Count > 0)
                        {
                            Seccion(col, "9. Cómputo de materiales y presupuesto");
                            col.Item().Text($"Lista de precios: {pre.FechaLista.ToShortDateString()} — Moneda: {pre.Moneda}").Italic();
                            col.Item().PaddingTop(4).Table(t =>
                            {
                                t.ColumnsDefinition(c =>
                                {
                                    c.ConstantColumn(55);   // código
                                    c.RelativeColumn(3);    // descripción
                                    c.ConstantColumn(35);   // unidad
                                    c.ConstantColumn(50);   // cantidad
                                    c.ConstantColumn(65);   // p. unitario
                                    c.ConstantColumn(70);   // subtotal
                                });
                                Encabezado(t, "Código", "Descripción", "Un.", "Cant.", "P. Unit.", "Subtotal");
                                foreach (var it in pre.Items.OrderBy(i => i.Rubro))
                                    Fila(t, it.Codigo, it.Descripcion, it.Unidad, it.Cantidad.ToString("0.##"),
                                        $"{pre.Moneda}{it.PrecioUnitario:N2}", $"{pre.Moneda}{it.Subtotal:N2}");
                            });

                            col.Item().PaddingTop(8).AlignRight().Column(res =>
                            {
                                void Linea(string k, double v, bool bold = false)
                                {
                                    var txt = res.Item().Text($"{k}:  {pre.Moneda}{v:N2}");
                                    if (bold) txt.Bold().FontSize(12); else txt.FontSize(10);
                                }
                                Linea("Materiales", pre.CostoMateriales);
                                Linea("Mano de obra", pre.CostoManoObra);
                                Linea("Costo directo", pre.CostoDirecto);
                                Linea($"Gastos generales ({pre.GastosGeneralesPorc:0.#}%)", pre.GastosGenerales);
                                Linea($"Beneficio ({pre.BeneficioPorc:0.#}%)", pre.Beneficio);
                                Linea("Subtotal neto", pre.SubtotalNeto);
                                Linea($"IVA ({pre.IvaPorc:0.#}%)", pre.Iva);
                                res.Item().PaddingTop(3).LineHorizontal(1);
                                Linea("TOTAL", pre.Total, bold: true);
                            });

                            // Análisis de precios unitarios (solo ítems con APU)
                            var conApu = pre.Items.Where(i => i.Apu.Count > 0).ToList();
                            if (conApu.Count > 0)
                            {
                                Seccion(col, "10. Análisis de precios unitarios (APU)");
                                foreach (var it in conApu)
                                {
                                    col.Item().PaddingTop(6).Text($"{it.Codigo} — {it.Descripcion}  ({pre.Moneda}{it.PrecioUnitario:N2}/{it.Unidad})").SemiBold();
                                    col.Item().Table(t =>
                                    {
                                        t.ColumnsDefinition(c =>
                                        {
                                            c.RelativeColumn(3); c.ConstantColumn(60); c.ConstantColumn(35);
                                            c.ConstantColumn(55); c.ConstantColumn(60); c.ConstantColumn(65);
                                        });
                                        Encabezado(t, "Insumo", "Tipo", "Un.", "Cant.", "P.Unit.", "Costo");
                                        foreach (var c in it.Apu)
                                            Fila(t, c.Descripcion, c.Tipo.ToString(), c.Unidad,
                                                c.Cantidad.ToString("0.##"), $"{pre.Moneda}{c.PrecioUnitario:N2}", $"{pre.Moneda}{c.Costo:N2}");
                                    });
                                }
                            }
                        }

                        // ---- Firma ----
                        col.Item().PaddingTop(30).AlignRight().Column(f =>
                        {
                            f.Item().Width(200).LineHorizontal(1);
                            f.Item().Width(200).AlignCenter().Text(string.IsNullOrWhiteSpace(d.Proyectista) ? "Proyectista" : d.Proyectista);
                            if (!string.IsNullOrWhiteSpace(d.Matricula))
                                f.Item().Width(200).AlignCenter().Text($"Mat. {d.Matricula}").FontSize(9);
                        });
                    });

                    page.Footer().Row(row =>
                    {
                        row.RelativeItem().Text("LineCalc — Memoria técnica").FontSize(8).FontColor(Colors.Grey.Medium);
                        row.RelativeItem().AlignRight().Text(x =>
                        {
                            x.DefaultTextStyle(s => s.FontSize(8).FontColor(Colors.Grey.Medium));
                            x.Span("Página "); x.CurrentPageNumber(); x.Span(" de "); x.TotalPages();
                        });
                    });
                });
            }).GeneratePdf(rutaArchivo);
        }

        // Helpers de tabla ---------------------------------------------------
        private static void Seccion(ColumnDescriptor col, string titulo)
            => col.Item().Text(titulo).FontSize(13).Bold().FontColor(Colors.Blue.Darken2);

        private static void Cols(TableDescriptor t, int n)
            => t.ColumnsDefinition(c => { for (int i = 0; i < n; i++) c.RelativeColumn(); });

        private static void Encabezado(TableDescriptor t, params string[] textos)
        {
            foreach (var s in textos)
                t.Cell().Background(Colors.Grey.Lighten3).Padding(3).Text(s).SemiBold();
        }

        private static void Fila(TableDescriptor t, params string[] textos)
        {
            foreach (var s in textos)
                t.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(3).Text(s);
        }

        // ============================================================
        // Método original (compatibilidad) — solo caída de tensión
        // ============================================================
        public void ExportarMemoriaTecnica(
            string rutaArchivo, string titulo, double tensionLineaKv, double longitudTotalKm,
            List<Transformador> transformadores, ResultadoLinea resultadoLinea, Conductor conductor)
        {
            Document.Create(container =>
            {
                container.Page(page =>
                {
                    page.Size(PageSizes.A4);
                    page.Margin(2, Unit.Centimetre);
                    page.DefaultTextStyle(x => x.FontSize(11));
                    page.Header().Text(titulo).FontSize(18).Bold().AlignCenter();
                    page.Content().PaddingVertical(15).Column(col =>
                    {
                        col.Item().Text($"Tensión de línea: {tensionLineaKv} kV — Longitud total: {longitudTotalKm} km").Bold();
                        col.Item().PaddingTop(10).Text("1. Transformadores").FontSize(14).Bold();
                        col.Item().Table(table =>
                        {
                            table.ColumnsDefinition(c => { c.RelativeColumn(); c.RelativeColumn(); c.RelativeColumn(); c.RelativeColumn(); });
                            table.Header(h =>
                            {
                                h.Cell().Text("ID").Bold(); h.Cell().Text("Distancia (km)").Bold();
                                h.Cell().Text("Usuarios").Bold(); h.Cell().Text("Potencia (kVA)").Bold();
                            });
                            foreach (var t in transformadores)
                            {
                                table.Cell().Text(t.Id); table.Cell().Text(t.DistanciaKm.ToString());
                                table.Cell().Text(t.Usuarios.Count.ToString()); table.Cell().Text(t.PotenciaNormalizadaKva().ToString());
                            }
                        });
                        col.Item().PaddingTop(15).Text("2. Cálculo eléctrico").FontSize(14).Bold();
                        col.Item().Text($"Conductor: {conductor.Nombre} (R={conductor.ResistenciaOhmKm} Ω/km, X={conductor.ReactanciaOhmKm} Ω/km)");
                        col.Item().Table(table =>
                        {
                            table.ColumnsDefinition(c => { c.RelativeColumn(); c.RelativeColumn(); c.RelativeColumn(); });
                            table.Header(h =>
                            {
                                h.Cell().Text("Tramo (km)").Bold(); h.Cell().Text("Corriente (A)").Bold(); h.Cell().Text("ΔV (V)").Bold();
                            });
                            foreach (var tr in resultadoLinea.Tramos)
                            {
                                table.Cell().Text($"{tr.DesdeKm}-{tr.HastaKm}");
                                table.Cell().Text(tr.CorrienteA.ToString("F2"));
                                table.Cell().Text(tr.CaidaTensionV.ToString("F2"));
                            }
                        });
                        col.Item().PaddingTop(10)
                            .Text($"ΔV total = {resultadoLinea.CaidaTensionTotalV:F2} V ({resultadoLinea.CaidaTensionPorcentual:F3}%) — " +
                                  $"Cumple normativa: {(resultadoLinea.CumpleNormativa ? "Sí" : "No")}").Bold();
                    });
                    page.Footer().AlignCenter().Text(x =>
                    {
                        x.Span("Página "); x.CurrentPageNumber(); x.Span(" de "); x.TotalPages();
                    });
                });
            }).GeneratePdf(rutaArchivo);
        }
    }
}
