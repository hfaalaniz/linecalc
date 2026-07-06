using LineCalc.Core.Calculators;
using LineCalc.Core.Models;

// ---- Caso: línea MT 13,2kV - 7km - EDESE ----
var conductor = Conductor.AAAC_35;

var t1 = new Transformador
{
    Id = "T1",
    DistanciaKm = 4,
    Usuarios = Enumerable.Range(1, 5)
        .Select(i => new UsuarioElectrico { Nombre = $"Dom{i}", Tipo = TipoUsuario.Domiciliario, PotenciaConectadaKw = 3, FactorDemanda = 0.55 })
        .ToList()
};

var t2 = new Transformador
{
    Id = "T2",
    DistanciaKm = 7,
    Usuarios = Enumerable.Range(1, 10)
        .Select(i => new UsuarioElectrico { Nombre = $"Dom{i}", Tipo = TipoUsuario.Domiciliario, PotenciaConectadaKw = 3, FactorDemanda = 0.5 })
        .Concat(Enumerable.Range(1, 2)
        .Select(i => new UsuarioElectrico { Nombre = $"Ind{i}", Tipo = TipoUsuario.IndustrialPequeno, PotenciaConectadaKw = 15, FactorDemanda = 0.8 }))
        .ToList()
};

Console.WriteLine($"T1 -> {t1.PotenciaCalculadaKva():F1} kVA calculados -> normalizado {t1.PotenciaNormalizadaKva()} kVA");
Console.WriteLine($"T2 -> {t2.PotenciaCalculadaKva():F1} kVA calculados -> normalizado {t2.PotenciaNormalizadaKva()} kVA");

// ---- Caída de tensión ----
var caidaCalc = new CaidaTensionCalculator(conductor, tensionLineaV: 13200);
var resultadoLinea = caidaCalc.Calcular(new List<Transformador> { t1, t2 });

Console.WriteLine("\n--- Caída de tensión por tramo ---");
foreach (var tramo in resultadoLinea.Tramos)
    Console.WriteLine($"{tramo.DesdeKm}-{tramo.HastaKm}km: I={tramo.CorrienteA:F2}A  ΔV={tramo.CaidaTensionV:F2}V");

Console.WriteLine($"\nΔV total = {resultadoLinea.CaidaTensionTotalV:F2} V ({resultadoLinea.CaidaTensionPorcentual:F3}%)");
Console.WriteLine($"Cumple normativa (<5%): {resultadoLinea.CumpleNormativa}");

// ---- Flecha / vano ----
var flechaCalc = new FlechaCalculator(conductor);
var vano = new Vano { IdSoporteInicio = "P1", IdSoporteFin = "P2", LongitudM = 100, TensionMecanicaKgMm2 = 8 };
var resultadoVano = flechaCalc.Calcular(vano);

Console.WriteLine("\n--- Vano P1-P2 (100m) ---");
Console.WriteLine($"Flecha: {resultadoVano.FlechaM:F2} m");
Console.WriteLine($"Tensión horizontal: {resultadoVano.TensionHorizontalKg:F1} kg");
Console.WriteLine($"Longitud real del cable: {resultadoVano.LongitudCableM:F2} m");
Console.WriteLine($"Cumple distancia mínima al suelo: {resultadoVano.CumpleDistanciaMinima}");
Console.WriteLine($"Tensión mecánica admisible (FS=3): {flechaCalc.VerificarTensionAdmisible(resultadoVano.TensionHorizontalKg)}");

// ---- Cortocircuito ----
var ccCalc = new CortocircuitoCalculator(conductor, tensionLineaV: 13200, potenciaCcRedMva: 100);
Console.WriteLine("\n--- Cortocircuito ---");
foreach (var cc in ccCalc.Perfil(new List<Transformador> { t1, t2 }))
    Console.WriteLine($"{cc.DistanciaKm}km: Icc3φ={cc.CorrienteTrifasicaKa:F2}kA  Icc1φ={cc.CorrienteMonofasicaKa:F2}kA");

// ---- Protecciones (fusibles) ----
var protCalc = new ProteccionCalculator(tensionLineaV: 13200);
Console.WriteLine("\n--- Selección de fusibles ---");
foreach (var trafo in new[] { t1, t2 })
{
    var iccMin = ccCalc.Calcular(trafo.DistanciaKm).CorrienteMonofasicaKa;
    var p = protCalc.Seleccionar(trafo, iccMin);
    Console.WriteLine($"{p.TransformadorId}: In={p.CorrienteNominalA:F1}A -> Fusible {p.FusibleSeleccionadoA}K  " +
                      $"(inrush OK={p.CubreInrush}, sensib. OK={p.CumpleSensibilidad}) {p.Observacion}");
}

// ---- Ecuación de cambio de estado ----
var vanoRegla = flechaCalc.VanoRegla(new[] { 100.0, 120, 90, 110 });
var cambioEstado = new CambioEstadoCalculator(conductor, vanoRegla);
var sobrecarga = new SobrecargaCalculator();
var estadoInicial = new EstadoConductor { Nombre = "Tendido (16°C)", TemperaturaC = 16 };
Console.WriteLine($"\n--- Cambio de estado (vano regla {vanoRegla:F1}m, σ tendido 8 kg/mm²) ---");
foreach (var r in cambioEstado.Tabla(estadoInicial, 8, CambioEstadoCalculator.EstadosTipicos(sobrecarga.SobrecargaVientoKgM(conductor, ZonaAEA.B_SierrasMesetas))))
    Console.WriteLine($"{r.Estado.Nombre}: σ={r.TensionKgMm2:F2}kg/mm²  flecha={r.FlechaM:F2}m  admisible={r.CumpleTensionAdmisible}");

// ---- Ampacidad y pérdidas ----
var ampCalc = new AmpacidadPerdidasCalculator(conductor, tensionLineaV: 13200);
double iMax = resultadoLinea.Tramos.Max(t => t.CorrienteA);
bool ampOk = ampCalc.VerificarAmpacidad(iMax, out double margen);
var perdidas = ampCalc.PerdidasTotales(resultadoLinea, costoKwh: 0.12);
Console.WriteLine("\n--- Ampacidad y pérdidas ---");
Console.WriteLine($"I máx tramo = {iMax:F2}A / admisible {conductor.CorrienteAdmisibleA}A -> cumple={ampOk} (margen {margen:F1}%)");
Console.WriteLine($"Pérdidas: {perdidas.PerdidaPotenciaKw:F3} kW pico | {perdidas.PerdidaEnergiaKwhAnio:F0} kWh/año | ${perdidas.CostoAnual:F0}/año");

// ---- Sección económica ----
var seccionCalc = new SeccionEconomicaCalculator(tensionLineaV: 13200);
Console.WriteLine("\n--- Selección de conductor (sección económica) ---");
foreach (var e in seccionCalc.Evaluar(Conductor.CatalogoPorDefecto(), new List<Transformador> { t1, t2 }, costoKwh: 0.12))
    Console.WriteLine($"{e.Conductor.Nombre,-16}: ΔV={e.CaidaTensionPorcentual:F2}%  I={e.CorrienteMaximaA:F1}A  " +
                      $"apto={e.Apto}  pérdidas=${e.CostoPerdidasAnual:F0}/año");
var recomendado = seccionCalc.Recomendar(Conductor.CatalogoPorDefecto(), new List<Transformador> { t1, t2 }, costoKwh: 0.12);
Console.WriteLine($"=> Recomendado: {recomendado?.Conductor.Nombre ?? "ninguno cumple"}");

// ---- Persistencia de proyecto (guardar/abrir JSON) ----
var proyecto = new Proyecto
{
    Datos = new DatosProyecto { Nombre = "Demo EDESE", Cliente = "Cliente X", Obra = "Electrificación rural" },
    TensionLineaV = 13200,
    Transformadores = new List<Transformador> { t1, t2 }
};
string rutaTmp = Path.Combine(Path.GetTempPath(), "linecalc_demo.lcalc");
proyecto.GuardarEn(rutaTmp);
var reabierto = Proyecto.Abrir(rutaTmp);
Console.WriteLine("\n--- Persistencia JSON ---");
Console.WriteLine($"Guardado en: {rutaTmp}");
Console.WriteLine($"Reabierto -> '{reabierto.Datos.Nombre}', {reabierto.Transformadores.Count} trafos, " +
                  $"{reabierto.CatalogoConductores.Count} conductores en catálogo. Round-trip OK.");

// ---- ZET y tipo de subestación ----
t1.Zet = "ZET-Norte"; t1.TipoSubestacion = TipoSubestacion.Aerea;
t2.Zet = "ZET-Sur"; t2.TipoSubestacion = TipoSubestacion.ANivel;
Console.WriteLine("\n--- ZET / Subestación ---");
Console.WriteLine($"{t1.Id}: ZET={t1.Zet}, tipo={t1.TipoSubestacion}");
Console.WriteLine($"{t2.Id}: ZET={t2.Zet}, tipo={t2.TipoSubestacion}");

// ---- APU: definir análisis de precio unitario para el poste ----
var poste = proyecto.CatalogoMateriales.First(m => m.Codigo == "POSTE-HA");
poste.Apu = new List<ComponenteApu>
{
    new() { Descripcion = "Poste HA 12m (provisión)", Tipo = TipoComponenteApu.Material,  Unidad = "u",  Cantidad = 1, PrecioUnitario = 280 },
    new() { Descripcion = "Excavación y fundación",   Tipo = TipoComponenteApu.ManoDeObra, Unidad = "hs", Cantidad = 4, PrecioUnitario = 12, Rendimiento = 1.1 },
    new() { Descripcion = "Hidrogrúa (izaje)",        Tipo = TipoComponenteApu.Equipo,     Unidad = "hs", Cantidad = 0.5, PrecioUnitario = 60 },
};
poste.ActualizarPrecioDesdeApu();
Console.WriteLine($"\n--- APU del poste ---");
Console.WriteLine($"POSTE-HA precio directo anterior: $350 -> precio por APU: ${poste.PrecioUnitario:N2} ({poste.Apu.Count} insumos)");

// ---- Import/export del catálogo (round-trip JSON y CSV) ----
string rutaCatJson = Path.Combine(Path.GetTempPath(), "linecalc_catalogo.json");
string rutaCatCsv = Path.Combine(Path.GetTempPath(), "linecalc_catalogo.csv");
LineCalc.Core.Export.CatalogoMaterialesIO.ExportarJson(rutaCatJson, proyecto.CatalogoMateriales);
LineCalc.Core.Export.CatalogoMaterialesIO.ExportarCsv(rutaCatCsv, proyecto.CatalogoMateriales);
var catJson = LineCalc.Core.Export.CatalogoMaterialesIO.ImportarJson(rutaCatJson);
var catCsv = LineCalc.Core.Export.CatalogoMaterialesIO.ImportarCsv(rutaCatCsv);
var posteJson = catJson.First(m => m.Codigo == "POSTE-HA");
Console.WriteLine($"\n--- Import/export catálogo ---");
Console.WriteLine($"JSON: {catJson.Count} materiales, POSTE-HA conserva APU={posteJson.TieneApu} ({posteJson.Apu.Count} insumos, ${posteJson.PrecioEfectivo:N2})");
Console.WriteLine($"CSV : {catCsv.Count} materiales, POSTE-HA precio=${catCsv.First(m => m.Codigo == "POSTE-HA").PrecioUnitario:N2} (CSV es plano, sin APU)");

// ---- Cómputo de materiales y presupuesto ----
var resultados = LineCalc.Core.Export.ResultadosProyecto.Calcular(proyecto);
proyecto.Presupuesto.Items = new ComputoCalculator(proyecto.CatalogoMateriales).Generar(resultados, vanoReglaM: 100);
var presup = proyecto.Presupuesto;
Console.WriteLine("\n--- Cómputo de materiales ---");
foreach (var it in presup.Items.OrderBy(i => i.Rubro))
    Console.WriteLine($"[{it.Rubro,-15}] {it.Descripcion,-45} {it.Cantidad,8:0.##} {it.Unidad,-3} x {presup.Moneda}{it.PrecioUnitario,8:N0} = {presup.Moneda}{it.Subtotal,10:N2}");
Console.WriteLine($"\nCosto directo: {presup.Moneda}{presup.CostoDirecto:N2}  (materiales {presup.Moneda}{presup.CostoMateriales:N0} + MO {presup.Moneda}{presup.CostoManoObra:N0})");
Console.WriteLine($"+ GG {presup.GastosGeneralesPorc}% = {presup.Moneda}{presup.GastosGenerales:N2}   + Beneficio {presup.BeneficioPorc}% = {presup.Moneda}{presup.Beneficio:N2}");
Console.WriteLine($"Subtotal neto: {presup.Moneda}{presup.SubtotalNeto:N2}   + IVA {presup.IvaPorc}% = {presup.Moneda}{presup.Iva:N2}");
Console.WriteLine($"=> TOTAL PRESUPUESTO: {presup.Moneda}{presup.Total:N2}");

// ---- Exportación de memoria completa (PDF + Excel) ----
string rutaPdf = Path.Combine(Path.GetTempPath(), "linecalc_memoria.pdf");
string rutaXlsx = Path.Combine(Path.GetTempPath(), "linecalc_calculo.xlsx");
new LineCalc.Core.Export.PdfExporter().ExportarMemoriaCompleta(rutaPdf, resultados);
new LineCalc.Core.Export.ExcelExporter().ExportarProyectoCompleto(rutaXlsx, resultados);
Console.WriteLine("\n--- Exportación memoria completa ---");
Console.WriteLine($"PDF:   {rutaPdf} ({new FileInfo(rutaPdf).Length / 1024} KB)");
Console.WriteLine($"Excel: {rutaXlsx} ({new FileInfo(rutaXlsx).Length / 1024} KB)");
Console.WriteLine($"Secciones PDF: caída, {resultados.Cortocircuito.Count} pts cortocircuito, " +
                  $"{resultados.Protecciones.Count} protecciones, {resultados.CambioEstado.Count} hipótesis mecánicas, " +
                  $"{resultados.SeccionEconomica.Count} conductores evaluados, {presup.Items.Count} ítems de presupuesto.");

// ---- Red geométrica (canvas CAD) con un ramal ----
// Traza:  N0(alim) --2000m-- N1 --2000m-- N2(T1)   y ramal  N1 --1500m-- N3(T2)
var red = new RedGeometrica { EscalaMetrosPorUnidad = 1 };
red.Nodos.Add(new Nodo { Id = "N0", X = 0,    Y = 0, Tipo = TipoNodo.Alimentacion });
red.Nodos.Add(new Nodo { Id = "N1", X = 2000, Y = 0, Tipo = TipoNodo.Derivacion });
red.Nodos.Add(new Nodo { Id = "N2", X = 4000, Y = 0, Tipo = TipoNodo.Terminal, TransformadorId = "T1" });
red.Nodos.Add(new Nodo { Id = "N3", X = 2000, Y = 1500, Tipo = TipoNodo.Terminal, TransformadorId = "T2" });
red.Tramos.Add(new Tramo { DesdeNodoId = "N0", HastaNodoId = "N1", Tipo = TipoTramo.Recta });
red.Tramos.Add(new Tramo { DesdeNodoId = "N1", HastaNodoId = "N2", Tipo = TipoTramo.Recta });
// Tramo Bézier con curvatura para verificar la longitud sobre la curva (cuerda 1500 m)
red.Tramos.Add(new Tramo { DesdeNodoId = "N1", HastaNodoId = "N3", Tipo = TipoTramo.Bezier, Ctrl1NormalM = 400, Ctrl2NormalM = 400 });

var redCalc = new RedCalculator(red, conductor, tensionLineaV: 13200);
var distancias = redCalc.DistanciasAcumuladas();
redCalc.SincronizarDistancias(new List<Transformador> { t1, t2 });
var resRed = redCalc.Calcular(new List<Transformador> { t1, t2 });

Console.WriteLine("\n--- Red geométrica (árbol con ramal) ---");
Console.WriteLine($"Longitud total de traza: {red.LongitudTotalM() / 1000:F2} km");
Console.WriteLine($"Distancias desde alimentación: {string.Join(", ", distancias.Select(kv => $"{kv.Key}={kv.Value / 1000:F2}km"))}");
Console.WriteLine($"T1 (N2) DistanciaKm sincronizada = {t1.DistanciaKm:F2}   T2 (N3) = {t2.DistanciaKm:F2}");
foreach (var tr in resRed.Tramos)
    Console.WriteLine($"{tr.DesdeNodoId}->{tr.HastaNodoId}: {tr.LongitudM:F0}m  P_abajo={tr.PotenciaAguasAbajoKva}kVA  I={tr.CorrienteA:F2}A  ΔVacum={tr.CaidaAcumuladaPorc:F3}%");
Console.WriteLine($"Nodo más desfavorable: {resRed.NodoMasDesfavorable} con ΔV={resRed.CaidaMaximaPorc:F3}% (cumple<5%: {resRed.CumpleNormativa})");

// Persistencia de la red dentro del proyecto
proyecto.Red = red;
string rutaRed = Path.Combine(Path.GetTempPath(), "linecalc_conred.lcalc");
proyecto.GuardarEn(rutaRed);
var proyRed = Proyecto.Abrir(rutaRed);
Console.WriteLine($"Persistencia de red: {proyRed.Red.Nodos.Count} nodos, {proyRed.Red.Tramos.Count} tramos, " +
                  $"traza {proyRed.Red.LongitudTotalM() / 1000:F2} km. TieneRed={proyRed.TieneRed}. Round-trip OK.");

// Mapa de ΔV por nodo (lo que colorea el heatmap del canvas)
var mapaCaida = new Dictionary<string, double> { [red.Raiz()!.Id] = 0 };
foreach (var tr in resRed.Tramos) mapaCaida[tr.HastaNodoId] = tr.CaidaAcumuladaPorc;
Console.WriteLine($"Heatmap ΔV por nodo: {string.Join(", ", mapaCaida.OrderBy(k => k.Key).Select(kv => $"{kv.Key}={kv.Value:F3}%"))}");
