using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using LineCalc.Core.Models;

namespace LineCalc.Core.Export
{
    /// <summary>
    /// Importa y exporta el catálogo de materiales para reutilizar listas de precios entre proyectos.
    /// JSON preserva el APU completo; CSV es plano (una fila por material, sin desglose APU).
    /// </summary>
    public static class CatalogoMaterialesIO
    {
        private static readonly JsonSerializerOptions _opciones = new()
        {
            WriteIndented = true,
            Converters = { new JsonStringEnumConverter() }
        };

        // ---------------- JSON (formato completo, con APU) ----------------
        public static void ExportarJson(string ruta, List<Material> catalogo)
            => File.WriteAllText(ruta, JsonSerializer.Serialize(catalogo, _opciones));

        public static List<Material> ImportarJson(string ruta)
            => JsonSerializer.Deserialize<List<Material>>(File.ReadAllText(ruta), _opciones) ?? new List<Material>();

        // ---------------- CSV (plano, sin APU) ----------------
        public static void ExportarCsv(string ruta, List<Material> catalogo)
        {
            var sb = new StringBuilder();
            sb.AppendLine("Codigo;Descripcion;Rubro;Unidad;PrecioUnitario");
            foreach (var m in catalogo)
                sb.AppendLine($"{Esc(m.Codigo)};{Esc(m.Descripcion)};{m.Rubro};{Esc(m.Unidad)};" +
                              $"{m.PrecioEfectivo.ToString(CultureInfo.InvariantCulture)}");
            File.WriteAllText(ruta, sb.ToString(), new UTF8Encoding(true));
        }

        public static List<Material> ImportarCsv(string ruta)
        {
            var lista = new List<Material>();
            var lineas = File.ReadAllLines(ruta);
            for (int i = 0; i < lineas.Length; i++)
            {
                var linea = lineas[i];
                if (string.IsNullOrWhiteSpace(linea)) continue;
                // saltar encabezado
                if (i == 0 && linea.StartsWith("Codigo", StringComparison.OrdinalIgnoreCase)) continue;

                var campos = ParsearLinea(linea);
                if (campos.Count < 5) continue;

                Enum.TryParse<RubroMaterial>(campos[2].Trim(), true, out var rubro);
                double.TryParse(campos[4].Trim(), NumberStyles.Any, CultureInfo.InvariantCulture, out double precio);

                lista.Add(new Material
                {
                    Codigo = campos[0].Trim(),
                    Descripcion = campos[1].Trim(),
                    Rubro = rubro,
                    Unidad = string.IsNullOrWhiteSpace(campos[3]) ? "u" : campos[3].Trim(),
                    PrecioUnitario = precio
                });
            }
            return lista;
        }

        // ---------------- Fusión de catálogos ----------------
        /// <summary>
        /// Fusiona un catálogo importado dentro del actual: actualiza el precio de los códigos
        /// existentes y agrega los nuevos. Devuelve (actualizados, agregados).
        /// </summary>
        public static (int actualizados, int agregados) Fusionar(List<Material> actual, List<Material> importado)
        {
            int upd = 0, add = 0;
            foreach (var imp in importado)
            {
                var existente = actual.FirstOrDefault(m => m.Codigo.Equals(imp.Codigo, StringComparison.OrdinalIgnoreCase));
                if (existente != null)
                {
                    existente.Descripcion = imp.Descripcion;
                    existente.Rubro = imp.Rubro;
                    existente.Unidad = imp.Unidad;
                    existente.PrecioUnitario = imp.PrecioUnitario;
                    if (imp.TieneApu) existente.Apu = imp.Apu;
                    upd++;
                }
                else { actual.Add(imp); add++; }
            }
            return (upd, add);
        }

        // ---------------- Helpers CSV ----------------
        private static string Esc(string s)
            => s.Contains(';') || s.Contains('"') ? $"\"{s.Replace("\"", "\"\"")}\"" : s;

        private static List<string> ParsearLinea(string linea)
        {
            var campos = new List<string>();
            var sb = new StringBuilder();
            bool entreComillas = false;
            for (int i = 0; i < linea.Length; i++)
            {
                char c = linea[i];
                if (c == '"')
                {
                    if (entreComillas && i + 1 < linea.Length && linea[i + 1] == '"') { sb.Append('"'); i++; }
                    else entreComillas = !entreComillas;
                }
                else if (c == ';' && !entreComillas) { campos.Add(sb.ToString()); sb.Clear(); }
                else sb.Append(c);
            }
            campos.Add(sb.ToString());
            return campos;
        }
    }
}
