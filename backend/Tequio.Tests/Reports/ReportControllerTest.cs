using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Moq;
using System.Reflection;
using System.Security.Claims;
using Tequio.Api.Controllers;
using Tequio.Domain.Dtos;
using Tequio.Domain.Services;
using Xunit;

namespace Tequio.Tests.Reports
{
    /// <summary>
    /// Unit tests for <see cref="ReportController"/>.
    /// </summary>
    public class ReportControllerTest
    {
        private readonly Mock<IReportService> _reportServiceMock;
        private readonly Mock<ILogger<ReportController>> _loggerMock;
        private readonly ReportController _controller;

        /// <summary>
        /// Initializes a new instance of the <see cref="ReportControllerTest"/> class.
        /// </summary>
        public ReportControllerTest()
        {
            _reportServiceMock = new Mock<IReportService>();
            _loggerMock = new Mock<ILogger<ReportController>>();
            _controller = new ReportController(_reportServiceMock.Object, _loggerMock.Object);
        }

        /// <summary>
        /// Verifies manifest endpoint returns FileContentResult with XLSX MIME type and file name.
        /// </summary>
        [Fact]
        public async Task TestDownloadDeliveryManifestWithAuthenticatedProducerShouldReturnFileContentResult()
        {
            int batchId = 15;
            int producerId = 42;
            SetAuthenticatedUser(producerId, "Producer");

            GeneratedReportFileDto expected = new()
            {
                Content = [0x50, 0x4B, 0x03, 0x04],
                ContentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                FileName = "manifiesto-lote-15.xlsx"
            };

            _reportServiceMock
                .Setup(service => service.GenerateDeliveryManifestExcelAsync(
                    batchId,
                    producerId,
                    false,
                    It.IsAny<CancellationToken>()))
                .ReturnsAsync(expected);

            IActionResult actionResult = await _controller.DownloadDeliveryManifestAsync(
                batchId,
                CancellationToken.None);

            FileContentResult fileResult = Assert.IsType<FileContentResult>(actionResult);
            Assert.Equal(expected.ContentType, fileResult.ContentType);
            Assert.Equal(expected.FileName, fileResult.FileDownloadName);
            Assert.Equal(expected.Content, fileResult.FileContents);
        }

        /// <summary>
        /// Verifies sales report endpoint extracts admin flag from JWT and returns PDF FileContentResult.
        /// </summary>
        [Fact]
        public async Task TestDownloadSalesReportWithAuthenticatedAdminShouldReturnPdfFileContentResult()
        {
            int adminId = 1;
            SetAuthenticatedUser(adminId, "Admin");

            SalesReportFilterDto filter = new()
            {
                StartDate = new DateTime(2026, 1, 1),
                EndDate = new DateTime(2026, 12, 31)
            };

            GeneratedReportFileDto expected = new()
            {
                Content = "%PDF-1.7"u8.ToArray(),
                ContentType = "application/pdf",
                FileName = "reporte-ventas-tequio.pdf"
            };

            _reportServiceMock
                .Setup(service => service.GenerateSalesReportPdfAsync(
                    filter,
                    adminId,
                    true,
                    It.IsAny<CancellationToken>()))
                .ReturnsAsync(expected);

            IActionResult actionResult = await _controller.DownloadSalesReportAsync(
                filter,
                CancellationToken.None);

            FileContentResult fileResult = Assert.IsType<FileContentResult>(actionResult);
            Assert.Equal("application/pdf", fileResult.ContentType);
            Assert.Equal("reporte-ventas-tequio.pdf", fileResult.FileDownloadName);
            Assert.Equal(expected.Content, fileResult.FileContents);
        }

        /// <summary>
        /// Verifies delivery manifest endpoint enforces Producer, Admin, and MasterAdmin roles.
        /// </summary>
        [Fact]
        public void TestDownloadDeliveryManifestWithAuthorizeAttributeShouldRestrictToAllowedRoles()
        {
            MethodInfo? method = typeof(ReportController).GetMethod(
                nameof(ReportController.DownloadDeliveryManifestAsync));

            Assert.NotNull(method);
            AuthorizeAttribute? authorizeAttribute = method!.GetCustomAttribute<AuthorizeAttribute>();
            Assert.NotNull(authorizeAttribute);
            Assert.Equal("Producer,Admin,MasterAdmin", authorizeAttribute!.Roles);
        }

        /// <summary>
        /// Verifies sales report endpoint enforces Producer, Admin, and MasterAdmin roles.
        /// </summary>
        [Fact]
        public void TestDownloadSalesReportWithAuthorizeAttributeShouldRestrictToAllowedRoles()
        {
            MethodInfo? method = typeof(ReportController).GetMethod(
                nameof(ReportController.DownloadSalesReportAsync));

            Assert.NotNull(method);
            AuthorizeAttribute? authorizeAttribute = method!.GetCustomAttribute<AuthorizeAttribute>();
            Assert.NotNull(authorizeAttribute);
            Assert.Equal("Producer,Admin,MasterAdmin", authorizeAttribute!.Roles);
        }

        /// <summary>
        /// Configures a mock HttpContext with JWT-equivalent identity claims.
        /// </summary>
        private void SetAuthenticatedUser(int userId, string role)
        {
            Claim[] claims =
            [
                new Claim(ClaimTypes.NameIdentifier, userId.ToString()),
                new Claim(ClaimTypes.Role, role)
            ];

            ClaimsIdentity identity = new(claims, "TestAuth");
            ClaimsPrincipal principal = new(identity);

            _controller.ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = principal
                }
            };
        }
    }
}