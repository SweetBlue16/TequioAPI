using ClosedXML.Excel;
using Microsoft.Extensions.Logging;
using Moq;
using QuestPDF.Infrastructure;
using System.Text;
using Tequio.Domain.Constants;
using Tequio.Domain.Dtos;
using Tequio.Domain.Repositories;
using Tequio.Domain.Services;
using Tequio.Infrastructure.Services;
using Xunit;

namespace Tequio.Tests.Reports
{
    /// <summary>
    /// Unit tests for <see cref="ReportService"/>.
    /// </summary>
    public class ReportServiceTest
    {
        private readonly Mock<IReportRepository> _reportRepositoryMock;
        private readonly Mock<ILogger<ReportService>> _loggerMock;
        private readonly ReportService _reportService;

        /// <summary>
        /// Initializes a new instance of the <see cref="ReportServiceTest"/> class.
        /// </summary>
        public ReportServiceTest()
        {
            QuestPDF.Settings.License = LicenseType.Community;
            _reportRepositoryMock = new Mock<IReportRepository>();
            _loggerMock = new Mock<ILogger<ReportService>>();
            _reportService = new ReportService(_reportRepositoryMock.Object, _loggerMock.Object);
        }

        /// <summary>
        /// Verifies Excel manifest generation returns non-empty XLSX bytes, valid MIME type, and expected file name.
        /// </summary>
        [Fact]
        public async Task TestGenerateDeliveryManifestExcelWithValidBatchShouldReturnXlsxFile()
        {
            int batchId = 15;
            int producerId = 7;

            IReadOnlyList<DeliveryManifestRowDto> rows =
            [
                new DeliveryManifestRowDto
                {
                    BatchId = batchId,
                    BatchName = "Café de Altura Coatepec",
                    BatchStatus = "CONFIRMED",
                    BatchDeadline = new DateTime(2026, 12, 15),
                    BatchMinimumGoal = 10,
                    BaseProductName = "Café Molido",
                    MeasurementUnit = "kg",
                    DeliveryPointId = 3,
                    DeliveryPointName = "Parque Juárez",
                    DeliveryPointAddress = "Enríquez s/n, Centro, Xalapa",
                    DeliveryPointCity = "Xalapa",
                    ProducerId = producerId,
                    ProducerFullName = "Ana López",
                    ProducerEmail = "ana@tequio.mx",
                    OrderId = 101,
                    OrderFolio = "ORD-000101",
                    BuyerId = 22,
                    BuyerFullName = "Carlos Pérez",
                    BuyerEmail = "carlos@correo.mx",
                    BuyerPhoneNumber = "2281234567",
                    TransactionDate = new DateTime(2026, 12, 1),
                    OrderDetailId = 501,
                    PackageId = 9,
                    PackageName = "Bolsa 1 kg",
                    PackageContent = "1 kg",
                    Quantity = 2,
                    UnitPrice = 180.00m,
                    LineSubtotal = 360.00m,
                    OrderTotalPaid = 360.00m,
                    PaymentStatus = "PAID",
                    DeliveryStatus = "PENDING"
                }
            ];

            _reportRepositoryMock
                .Setup(repo => repo.GetDeliveryManifestAsync(
                    batchId,
                    producerId,
                    false,
                    It.IsAny<CancellationToken>()))
                .ReturnsAsync(rows);

            GeneratedReportFileDto result = await _reportService.GenerateDeliveryManifestExcelAsync(
                batchId,
                producerId,
                false,
                CancellationToken.None);

            Assert.NotNull(result);
            Assert.NotEmpty(result.Content);
            Assert.Equal(
                "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                result.ContentType);
            Assert.Equal("manifiesto-lote-15.xlsx", result.FileName);
            Assert.Equal((byte)'P', result.Content[0]);
            Assert.Equal((byte)'K', result.Content[1]);
            using var workbook = new XLWorkbook(new MemoryStream(result.Content));
            var sheet = Assert.Single(workbook.Worksheets);
            var folio = Assert.Single(sheet.CellsUsed(), cell => cell.GetFormattedString() == "ORD-000101");
            var row = sheet.Row(folio.Address.RowNumber);
            Assert.Equal("Carlos Pérez", row.Cell(2).GetString());
            Assert.Equal(2, row.Cell(6).GetValue<int>());
            Assert.Equal(180.00m, row.Cell(7).GetValue<decimal>());
            Assert.Equal(360.00m, row.Cell(8).GetValue<decimal>());

        }

        /// <summary>
        /// Verifies a producer attempting to download another producer's batch manifest receives 403 Forbidden.
        /// </summary>
        [Fact]
        public async Task TestGenerateDeliveryManifestExcelWithForeignBatchShouldThrowReportAccessForbiddenException()
        {
            int batchId = 15;
            int requestingProducerId = 99;

            IReadOnlyList<DeliveryManifestRowDto> foreignRows =
            [
                new DeliveryManifestRowDto
                {
                    BatchId = batchId,
                    ProducerId = 7,
                    OrderFolio = "ORD-000101"
                }
            ];

            _reportRepositoryMock
                .Setup(repo => repo.GetDeliveryManifestAsync(
                    batchId,
                    requestingProducerId,
                    false,
                    It.IsAny<CancellationToken>()))
                .ReturnsAsync(foreignRows);

            ReportAccessForbiddenException exception = await Assert.ThrowsAsync<ReportAccessForbiddenException>(
                () => _reportService.GenerateDeliveryManifestExcelAsync(
                    batchId,
                    requestingProducerId,
                    false,
                    CancellationToken.None));

            Assert.Equal(ErrorMessages.ManifestAccessForbidden, exception.Message);
        }

        /// <summary>
        /// Verifies PDF sales report generation returns valid %PDF byte signature and application/pdf MIME type.
        /// </summary>
        [Fact]
        public async Task TestGenerateSalesReportPdfWithValidFilterShouldReturnPdfFile()
        {
            SalesReportFilterDto filter = new()
            {
                StartDate = new DateTime(2026, 1, 1),
                EndDate = new DateTime(2026, 12, 31)
            };

            IReadOnlyList<SalesReportRowDto> rows =
            [
                new SalesReportRowDto
                {
                    OrderId = 205,
                    OrderFolio = "ORD-000205",
                    TransactionDate = new DateTime(2026, 11, 20),
                    BatchId = 15,
                    BatchName = "Miel Orgánica",
                    BaseProductName = "Miel de Abeja",
                    ProducerId = 7,
                    ProducerFullName = "Ana López",
                    BuyerFullName = "María García",
                    DeliveryPointName = "Parque Los Berros",
                    PackageCount = 3,
                    TotalPaid = 450.00m,
                    PaymentStatus = "PAID",
                    DeliveryStatus = "DELIVERED"
                }
            ];

            _reportRepositoryMock
                .Setup(repo => repo.GetSalesReportAsync(
                    filter.StartDate,
                    filter.EndDate,
                    7,
                    false,
                    It.IsAny<CancellationToken>()))
                .ReturnsAsync(rows);

            GeneratedReportFileDto result = await _reportService.GenerateSalesReportPdfAsync(
                filter,
                7,
                false,
                CancellationToken.None);

            Assert.NotNull(result);
            Assert.NotEmpty(result.Content);
            Assert.Equal("application/pdf", result.ContentType);
            Assert.Equal("reporte-ventas-tequio.pdf", result.FileName);
            string pdfHeader = Encoding.ASCII.GetString(result.Content, 0, 4);
            Assert.Equal("%PDF", pdfHeader);
        }

        /// <summary>
        /// Verifies PDF sales report throws ArgumentException when startDate is greater than endDate.
        /// </summary>
        [Fact]
        public async Task TestGenerateSalesReportPdfWithInvalidDateRangeShouldThrowArgumentException()
        {
            SalesReportFilterDto filter = new()
            {
                StartDate = new DateTime(2026, 12, 10),
                EndDate = new DateTime(2026, 12, 1)
            };

            ArgumentException exception = await Assert.ThrowsAsync<ArgumentException>(
                () => _reportService.GenerateSalesReportPdfAsync(filter, 7, false, CancellationToken.None));

            Assert.Equal(ErrorMessages.InvalidMetricsDateRange, exception.Message);
            _reportRepositoryMock.Verify(
                repo => repo.GetSalesReportAsync(
                    It.IsAny<DateTime?>(),
                    It.IsAny<DateTime?>(),
                    It.IsAny<int?>(),
                    It.IsAny<bool>(),
                    It.IsAny<CancellationToken>()),
                Times.Never);
        }
    }
}
