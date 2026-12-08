using ClosedXML.Excel;
using Microsoft.Extensions.Logging;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using System.Globalization;
using Tequio.Domain.Constants;
using Tequio.Domain.Dtos;
using Tequio.Domain.Repositories;
using Tequio.Domain.Services;

namespace Tequio.Infrastructure.Services
{
    /// <summary>
    /// Generates formatted Excel delivery manifests and PDF sales reports for Tequio.
    /// </summary>
    public sealed class ReportService : IReportService
    {
        private const string ExcelContentType =
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
        private const string PdfContentType = "application/pdf";
        private const string TequioTerracottaHex = "#D9481E";
        private const string TequioInkHex = "#18110A";
        private const string TequioGreenHex = "#1E6F43";
        private const string TequioSoftRowHex = "#FAF7F2";
        private const string TequioBorderHex = "#E5DDD3";

        private static readonly CultureInfo MexicanCulture = new("es-MX");

        private readonly IReportRepository _reportRepository;
        private readonly ILogger<ReportService> _logger;

        /// <summary>
        /// Initializes a new instance of the <see cref="ReportService"/> class.
        /// </summary>
        /// <param name="reportRepository">Reporting data repository.</param>
        /// <param name="logger">Service logger.</param>
        public ReportService(IReportRepository reportRepository, ILogger<ReportService> logger)
        {
            _reportRepository = reportRepository;
            _logger = logger;
        }

        /// <inheritdoc />
        public async Task<GeneratedReportFileDto> GenerateBuyerReceiptAsync(int orderId, int buyerId, CancellationToken cancellationToken)
        {
            var receipt = await _reportRepository.GetBuyerReceiptAsync(orderId, buyerId, cancellationToken)
                ?? throw new KeyNotFoundException("El comprobante no está disponible.");
            var locale = CultureInfo.GetCultureInfo("es-MX");
            var pdf = Document.Create(document => document.Page(page =>
            {
                page.Margin(36);
                page.Header().Text("TEQUIO · Comprobante de compra").FontSize(20);
                page.Content().Column(column =>
                {
                    column.Spacing(12);
                    column.Item().Text($"Pedido {receipt.OrderId}");
                    column.Item().Text(receipt.BatchName);
                    column.Item().Text(receipt.TransactionDate.ToString("d", locale));
                    column.Item().Text($"Total pagado: {receipt.TotalPaid.ToString("C", locale)} MXN");
                });
            })).GeneratePdf();
            return new GeneratedReportFileDto { Content = pdf, ContentType = "application/pdf", FileName = $"comprobante-{orderId}.pdf" };
        }

        /// <inheritdoc />
        public async Task<GeneratedReportFileDto> GenerateDeliveryManifestExcelAsync(
            int batchId,
            int userId,
            bool isAdmin,
            CancellationToken cancellationToken = default)
        {
            if (batchId <= 0)
            {
                throw new ArgumentException(ErrorMessages.InvalidBatchId);
            }

            if (!isAdmin && userId <= 0)
            {
                throw new ArgumentException(ErrorMessages.ManifestProducerIdRequired);
            }

            IReadOnlyList<DeliveryManifestRowDto> rows = await _reportRepository.GetDeliveryManifestAsync(
                batchId,
                isAdmin ? null : userId,
                isAdmin,
                cancellationToken);

            if (!isAdmin && rows.Any(row => row.ProducerId != userId))
            {
                _logger.LogWarning(
                    "Acceso denegado: el usuario {UserId} intentó descargar el manifiesto del lote {BatchId}.",
                    userId,
                    batchId);
                throw new ReportAccessForbiddenException(ErrorMessages.ManifestAccessForbidden);
            }

            byte[] content = BuildDeliveryManifestWorkbook(batchId, rows);
            string fileName = $"manifiesto-lote-{batchId}.xlsx";

            if (_logger.IsEnabled(LogLevel.Information))
            {
                _logger.LogInformation(
                    "Se generó el manifiesto Excel {FileName} con {RowCount} filas para el usuario {UserId}.",
                    fileName,
                    rows.Count,
                    userId);
            }

            return new GeneratedReportFileDto
            {
                Content = content,
                ContentType = ExcelContentType,
                FileName = fileName
            };
        }

        /// <inheritdoc />
        public async Task<GeneratedReportFileDto> GenerateSalesReportPdfAsync(
            SalesReportFilterDto? filter,
            int userId,
            bool isAdmin,
            CancellationToken cancellationToken = default)
        {
            DateTime? startDate = filter?.StartDate;
            DateTime? endDate = filter?.EndDate;

            if (startDate.HasValue && endDate.HasValue && startDate.Value > endDate.Value)
            {
                throw new ArgumentException(ErrorMessages.InvalidMetricsDateRange);
            }

            if (!isAdmin && userId <= 0)
            {
                throw new ArgumentException(ErrorMessages.InvalidMetricsProducerId);
            }

            IReadOnlyList<SalesReportRowDto> rows = await _reportRepository.GetSalesReportAsync(
                startDate,
                endDate,
                isAdmin ? null : userId,
                isAdmin,
                cancellationToken);

            byte[] content = BuildSalesReportPdf(rows, startDate, endDate, isAdmin);
            string fileName = "reporte-ventas-tequio.pdf";

            if (_logger.IsEnabled(LogLevel.Information))
            {
                _logger.LogInformation(
                    "Se generó el reporte PDF {FileName} con {RowCount} registros para el usuario {UserId}.",
                    fileName,
                    rows.Count,
                    userId);
            }

            return new GeneratedReportFileDto
            {
                Content = content,
                ContentType = PdfContentType,
                FileName = fileName
            };
        }

        /// <summary>
        /// Builds the formatted Excel workbook for the delivery manifest.
        /// </summary>
        private static byte[] BuildDeliveryManifestWorkbook(
            int batchId,
            IReadOnlyList<DeliveryManifestRowDto> rows)
        {
            using XLWorkbook workbook = new();
            IXLWorksheet worksheet = workbook.Worksheets.Add("Manifiesto de Entrega");

            XLColor terracotta = XLColor.FromHtml(TequioTerracottaHex);
            XLColor ink = XLColor.FromHtml(TequioInkHex);
            XLColor softRow = XLColor.FromHtml(TequioSoftRowHex);
            XLColor border = XLColor.FromHtml(TequioBorderHex);

            DeliveryManifestRowDto? firstRow = rows.FirstOrDefault();

            worksheet.Cell(1, 1).Value = firstRow != null
                ? $"TEQUIO — Manifiesto de Entrega: {firstRow.BatchName} (Lote #{batchId})"
                : $"TEQUIO — Manifiesto de Entrega (Lote #{batchId})";
            IXLRange titleRange = worksheet.Range(1, 1, 1, 10);
            titleRange.Merge();
            titleRange.Style.Font.Bold = true;
            titleRange.Style.Font.FontSize = 14;
            titleRange.Style.Font.FontColor = XLColor.White;
            titleRange.Style.Fill.BackgroundColor = terracotta;
            titleRange.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
            worksheet.Row(1).Height = 28;

            string subtitle = firstRow != null
                ? $"Producto: {firstRow.BaseProductName} | Punto de entrega: {firstRow.DeliveryPointName} | " +
                  $"Productor: {firstRow.ProducerFullName}"
                : $"Generado el {DateTime.Now.ToString("dd/MM/yyyy HH:mm", MexicanCulture)}";
            worksheet.Cell(2, 1).Value = subtitle;
            IXLRange subtitleRange = worksheet.Range(2, 1, 2, 10);
            subtitleRange.Merge();
            subtitleRange.Style.Font.FontColor = ink;
            subtitleRange.Style.Fill.BackgroundColor = softRow;
            worksheet.Row(2).Height = 20;

            string[] headers =
            [
                "Folio",
                "Comprador",
                "Correo del Comprador",
                "Teléfono",
                "Paquete",
                "Cantidad",
                "Precio Unitario",
                "Subtotal",
                "Estado de Pago",
                "Estado de Entrega"
            ];

            int headerRow = 4;

            for (int col = 0; col < headers.Length; col++)
            {
                IXLCell cell = worksheet.Cell(headerRow, col + 1);
                cell.Value = headers[col];
                cell.Style.Font.Bold = true;
                cell.Style.Font.FontColor = XLColor.White;
                cell.Style.Fill.BackgroundColor = terracotta;
                cell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                cell.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
                cell.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
                cell.Style.Border.OutsideBorderColor = border;
            }

            worksheet.Row(headerRow).Height = 24;

            int currentRow = headerRow + 1;

            if (rows.Count == 0)
            {
                worksheet.Cell(currentRow, 1).Value = "No hay órdenes registradas para este lote.";
                IXLRange emptyRange = worksheet.Range(currentRow, 1, currentRow, headers.Length);
                emptyRange.Merge();
                emptyRange.Style.Font.Italic = true;
                emptyRange.Style.Font.FontColor = ink;
                emptyRange.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            }
            else
            {
                foreach (DeliveryManifestRowDto row in rows)
                {
                    worksheet.Cell(currentRow, 1).Value = row.OrderFolio;
                    worksheet.Cell(currentRow, 2).Value = row.BuyerFullName;
                    worksheet.Cell(currentRow, 3).Value = row.BuyerEmail;
                    worksheet.Cell(currentRow, 4).Value = row.BuyerPhoneNumber ?? "Sin teléfono";
                    worksheet.Cell(currentRow, 5).Value =
                        $"{row.PackageName} ({row.PackageContent})";
                    worksheet.Cell(currentRow, 6).Value = row.Quantity;
                    worksheet.Cell(currentRow, 7).Value = row.UnitPrice;
                    worksheet.Cell(currentRow, 8).Value = row.LineSubtotal;
                    worksheet.Cell(currentRow, 9).Value = TranslateStatus(row.PaymentStatus);
                    worksheet.Cell(currentRow, 10).Value = TranslateStatus(row.DeliveryStatus);

                    IXLRange dataRange = worksheet.Range(currentRow, 1, currentRow, headers.Length);
                    dataRange.Style.Font.FontColor = ink;
                    dataRange.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
                    dataRange.Style.Border.InsideBorder = XLBorderStyleValues.Thin;
                    dataRange.Style.Border.OutsideBorderColor = border;
                    dataRange.Style.Border.InsideBorderColor = border;

                    if (currentRow % 2 == 0)
                    {
                        dataRange.Style.Fill.BackgroundColor = softRow;
                    }

                    worksheet.Cell(currentRow, 6).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                    worksheet.Cell(currentRow, 7).Style.NumberFormat.Format = "$#,##0.00";
                    worksheet.Cell(currentRow, 8).Style.NumberFormat.Format = "$#,##0.00";
                    worksheet.Cell(currentRow, 9).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                    worksheet.Cell(currentRow, 10).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;

                    currentRow++;
                }

                worksheet.Cell(currentRow, 5).Value = "Totales";
                worksheet.Cell(currentRow, 5).Style.Font.Bold = true;
                worksheet.Cell(currentRow, 5).Style.Font.FontColor = ink;
                worksheet.Cell(currentRow, 6).Value = rows.Sum(r => r.Quantity);
                worksheet.Cell(currentRow, 6).Style.Font.Bold = true;
                worksheet.Cell(currentRow, 6).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                worksheet.Cell(currentRow, 8).Value = rows.Sum(r => r.LineSubtotal);
                worksheet.Cell(currentRow, 8).Style.Font.Bold = true;
                worksheet.Cell(currentRow, 8).Style.NumberFormat.Format = "$#,##0.00";
                worksheet.Cell(currentRow, 8).Style.Font.FontColor = XLColor.FromHtml(TequioGreenHex);

                IXLRange tableRange = worksheet.Range(headerRow, 1, currentRow - 1, headers.Length);
                tableRange.SetAutoFilter();
            }

            worksheet.Columns().AdjustToContents();

            using MemoryStream stream = new();
            workbook.SaveAs(stream);
            return stream.ToArray();
        }

        /// <summary>
        /// Builds the formatted PDF sales report using QuestPDF.
        /// </summary>
        private static byte[] BuildSalesReportPdf(
            IReadOnlyList<SalesReportRowDto> rows,
            DateTime? startDate,
            DateTime? endDate,
            bool isAdmin)
        {
            decimal totalRevenue = rows.Sum(r => r.TotalPaid);
            int totalPackages = rows.Sum(r => r.PackageCount);
            string periodLabel = FormatPeriodLabel(startDate, endDate);
            string scopeLabel = isAdmin ? "Reporte Global (Administración)" : "Reporte de Ventas del Productor";

            Document document = Document.Create(container =>
            {
                container.Page(page =>
                {
                    page.Size(PageSizes.Letter.Landscape());
                    page.Margin(28);
                    page.DefaultTextStyle(style => style
                        .FontSize(9.5f)
                        .FontColor(TequioInkHex));

                    page.Header().Column(column =>
                    {
                        column.Spacing(4);
                        column.Item().Row(row =>
                        {
                            row.RelativeItem().Column(left =>
                            {
                                left.Item().Text("TEQUIO")
                                    .FontSize(18)
                                    .Bold()
                                    .FontColor(TequioTerracottaHex);
                                left.Item().Text(scopeLabel)
                                    .FontSize(11)
                                    .SemiBold()
                                    .FontColor(TequioInkHex);
                            });

                            row.ConstantItem(220).AlignRight().Column(right =>
                            {
                                right.Item().Text($"Periodo: {periodLabel}").FontSize(9);
                                right.Item().Text(
                                    $"Generado: {DateTime.Now.ToString("dd/MM/yyyy HH:mm", MexicanCulture)}")
                                    .FontSize(9);
                            });
                        });

                        column.Item().PaddingTop(4).LineHorizontal(1.5f).LineColor(TequioTerracottaHex);
                    });

                    page.Content().PaddingVertical(12).Column(column =>
                    {
                        column.Spacing(12);

                        column.Item().Row(row =>
                        {
                            row.Spacing(10);
                            BuildKpiCard(row.RelativeItem(), "Total de Órdenes", rows.Count.ToString(), TequioInkHex);
                            BuildKpiCard(
                                row.RelativeItem(),
                                "Paquetes Vendidos",
                                totalPackages.ToString(),
                                TequioTerracottaHex);
                            BuildKpiCard(
                                row.RelativeItem(),
                                "Monto Total",
                                totalRevenue.ToString("C2", MexicanCulture),
                                TequioGreenHex);
                        });

                        if (rows.Count == 0)
                        {
                            column.Item()
                                .PaddingTop(24)
                                .AlignCenter()
                                .Text("No se encontraron ventas registradas en el periodo seleccionado.")
                                .Italic()
                                .FontSize(11);
                        }
                        else
                        {
                            column.Item().Table(table =>
                            {
                                table.ColumnsDefinition(columns =>
                                {
                                    columns.ConstantColumn(72);
                                    columns.ConstantColumn(76);
                                    columns.RelativeColumn(2.2f);
                                    columns.RelativeColumn(2f);
                                    columns.ConstantColumn(58);
                                    columns.ConstantColumn(74);
                                    columns.ConstantColumn(74);
                                    columns.ConstantColumn(82);
                                });

                                table.Header(header =>
                                {
                                    string[] headers =
                                    [
                                        "Folio",
                                        "Fecha",
                                        "Lote / Producto",
                                        "Comprador",
                                        "Paquetes",
                                        "Pago",
                                        "Entrega",
                                        "Total"
                                    ];

                                    foreach (string title in headers)
                                    {
                                        header.Cell()
                                            .Background(TequioTerracottaHex)
                                            .Padding(6)
                                            .Text(title)
                                            .FontColor(Colors.White)
                                            .Bold()
                                            .FontSize(9);
                                    }
                                });

                                for (int index = 0; index < rows.Count; index++)
                                {
                                    SalesReportRowDto item = rows[index];
                                    string background = index % 2 == 0 ? "#FFFFFF" : TequioSoftRowHex;

                                    AddBodyCell(table, item.OrderFolio, background);
                                    AddBodyCell(
                                        table,
                                        item.TransactionDate.ToString("dd/MM/yyyy", MexicanCulture),
                                        background);
                                    AddBodyCell(
                                        table,
                                        $"{item.BatchName} ({item.BaseProductName})",
                                        background);
                                    AddBodyCell(table, item.BuyerFullName, background);
                                    AddBodyCell(table, item.PackageCount.ToString(), background, alignCenter: true);
                                    AddBodyCell(table, TranslateStatus(item.PaymentStatus), background);
                                    AddBodyCell(table, TranslateStatus(item.DeliveryStatus), background);
                                    AddBodyCell(
                                        table,
                                        item.TotalPaid.ToString("C2", MexicanCulture),
                                        background,
                                        alignRight: true);
                                }
                            });
                        }
                    });

                    page.Footer().AlignCenter().Text(text =>
                    {
                        text.Span("Tequio — Reporte de Ventas | Página ").FontSize(8.5f);
                        text.CurrentPageNumber().FontSize(8.5f);
                        text.Span(" de ").FontSize(8.5f);
                        text.TotalPages().FontSize(8.5f);
                    });
                });
            });

            return document.GeneratePdf();
        }

        /// <summary>
        /// Renders a KPI summary card inside the PDF header section.
        /// </summary>
        private static void BuildKpiCard(IContainer container, string label, string value, string valueColor)
        {
            container
                .Background(TequioSoftRowHex)
                .Border(1)
                .BorderColor(TequioBorderHex)
                .Padding(8)
                .Column(column =>
                {
                    column.Item().Text(label).FontSize(8.5f).FontColor(TequioInkHex);
                    column.Item().Text(value).FontSize(13).Bold().FontColor(valueColor);
                });
        }

        /// <summary>
        /// Adds a styled data cell to the PDF sales table.
        /// </summary>
        private static void AddBodyCell(
            TableDescriptor table,
            string text,
            string backgroundHex,
            bool alignCenter = false,
            bool alignRight = false)
        {
            IContainer cell = table.Cell()
                .Background(backgroundHex)
                .BorderBottom(0.5f)
                .BorderColor(TequioBorderHex)
                .Padding(5);

            if (alignCenter)
            {
                cell.AlignCenter().Text(text).FontSize(8.5f);
            }
            else if (alignRight)
            {
                cell.AlignRight().Text(text).FontSize(8.5f);
            }
            else
            {
                cell.Text(text).FontSize(8.5f);
            }
        }

        /// <summary>
        /// Formats the selected date range in Spanish for the PDF header.
        /// </summary>
        private static string FormatPeriodLabel(DateTime? startDate, DateTime? endDate)
        {
            if (startDate.HasValue && endDate.HasValue)
            {
                return $"{startDate.Value.ToString("dd/MM/yyyy", MexicanCulture)} - " +
                       $"{endDate.Value.ToString("dd/MM/yyyy", MexicanCulture)}";
            }

            if (startDate.HasValue)
            {
                return $"Desde {startDate.Value.ToString("dd/MM/yyyy", MexicanCulture)}";
            }

            if (endDate.HasValue)
            {
                return $"Hasta {endDate.Value.ToString("dd/MM/yyyy", MexicanCulture)}";
            }

            return "Histórico completo";
        }

        /// <summary>
        /// Translates internal status codes to clear Spanish labels for exported documents.
        /// </summary>
        private static string TranslateStatus(string status)
        {
            return status.Trim().ToUpperInvariant() switch
            {
                "PAID" or "PAGADO" => "Pagado",
                "PENDING" or "PENDIENTE" => "Pendiente",
                "CONFIRMED" or "CONFIRMADO" => "Confirmado",
                "COMPLETED" or "COMPLETADO" => "Completado",
                "CANCELLED" or "CANCELED" or "CANCELADO" => "Cancelado",
                "FAILED" or "FALLIDO" => "Fallido",
                "DELIVERED" or "ENTREGADO" => "Entregado",
                _ => status
            };
        }
    }
}
