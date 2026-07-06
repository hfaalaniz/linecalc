# LineCalc

Herramienta de cálculo para el diseño de **líneas eléctricas de media y baja tensión**, orientada a electrificación rural y redes de distribución (caso base: línea MT 13,2 kV). Genera la memoria de cálculo, el cómputo de materiales y el presupuesto de la obra.

## Características

- **Cálculo eléctrico**
  - Caída de tensión por tramo y total (verificación de normativa < 5 %).
  - Ampacidad y pérdidas de potencia/energía con costo anual.
  - Cortocircuito trifásico y monofásico a lo largo de la traza.
  - Selección de protecciones (fusibles) con verificación de inrush y sensibilidad.
  - Sección económica: evalúa un catálogo de conductores y recomienda el óptimo.
  - Dimensionamiento de transformadores a partir de usuarios, potencia y factor de demanda.
- **Cálculo mecánico**
  - Flecha, tensión horizontal y longitud de cable por vano.
  - Ecuación de cambio de estado y vano regla, con hipótesis de sobrecarga (viento/hielo, zonas AEA).
- **Traza geométrica (canvas CAD)**
  - Red de nodos y tramos (rectas y curvas Bézier) con cálculo de distancias acumuladas.
  - Sincronización automática de la distancia de cada transformador con lo dibujado.
  - Heatmap de caída de tensión por nodo.
- **Cómputo y presupuesto**
  - Catálogo de materiales con **Análisis de Precio Unitario (APU)**.
  - Cómputo de materiales, gastos generales, beneficio e IVA.
- **Persistencia e informes**
  - Proyecto en formato JSON (`.lcalc`), import/export de catálogo (JSON y CSV).
  - Exportación de la memoria técnica completa a **PDF** (QuestPDF) y **Excel** (ClosedXML).

## Estructura del proyecto

| Proyecto | Descripción |
|----------|-------------|
| `LineCalc.Core` | Librería con los modelos, calculadoras y exportadores. Sin dependencias de UI. |
| `LineCalc.Demo` | Aplicación de consola que ejecuta un caso completo de extremo a extremo. |
| `LineCalc.WinForms` | Interfaz de escritorio (Windows Forms) con el canvas CAD y los paneles de propiedades. |

## Requisitos

- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)
- La aplicación de escritorio (`LineCalc.WinForms`) requiere **Windows** (target `net8.0-windows`, Windows Forms). El núcleo y la demo son multiplataforma.

## Uso

Ejecutar la demo de consola (muestra todos los cálculos sobre un caso de ejemplo):

```bash
dotnet run --project LineCalc.Demo
```

Ejecutar la aplicación de escritorio (solo Windows):

```bash
dotnet run --project LineCalc.WinForms
```

## Dependencias principales

- [QuestPDF](https://www.questpdf.com/) — generación de la memoria en PDF.
- [ClosedXML](https://github.com/ClosedXML/ClosedXML) — exportación a Excel.
- [SkiaSharp](https://github.com/mono/SkiaSharp) — render del canvas CAD en la interfaz.

## Licencia

Sin licencia definida. Todos los derechos reservados por el autor salvo indicación en contrario.
