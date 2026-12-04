using System.Reflection;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Moq;
using Tequio.Api.Controllers;
using Tequio.Domain.Dtos;
using Tequio.Domain.Services;
using Xunit;

namespace Tequio.Tests.Metrics
{
    /// <summary>
    /// Unit tests for <see cref="MetricsController"/>.
    /// </summary>
    public class MetricsControllerTest
    {
        private readonly Mock<IMetricsService> _metricsServiceMock;
        private readonly Mock<ILogger<MetricsController>> _loggerMock;
        private readonly MetricsController _controller;

        /// <summary>
        /// Initializes a new instance of the <see cref="MetricsControllerTest"/> class.
        /// </summary>
        public MetricsControllerTest()
        {
            _metricsServiceMock = new Mock<IMetricsService>();
            _loggerMock = new Mock<ILogger<MetricsController>>();
            _controller = new MetricsController(_metricsServiceMock.Object, _loggerMock.Object);
        }

        /// <summary>
        /// Verifies producer endpoint extracts producerId strictly from JWT claims and returns 200 OK.
        /// </summary>
        [Fact]
        public async Task TestGetProducerDashboardWithAuthenticatedProducerShouldReturnOkWithJwtProducerId()
        {
            int expectedProducerId = 77;
            SetAuthenticatedUser(expectedProducerId, "Producer");

            MetricsDateFilterDto filter = new()
            {
                StartDate = new DateTime(2026, 1, 1),
                EndDate = new DateTime(2026, 6, 30)
            };

            ProducerDashboardResponseDto expected = new()
            {
                ProducerId = expectedProducerId,
                Summary = new ProducerKpiSummaryDto
                {
                    ConfirmedRevenue = 4200.50m,
                    PaidOrderCount = 14
                }
            };

            _metricsServiceMock
                .Setup(service => service.GetProducerDashboardAsync(
                    expectedProducerId,
                    filter,
                    It.IsAny<CancellationToken>()))
                .ReturnsAsync(expected);

            IActionResult actionResult = await _controller.GetProducerDashboardAsync(filter, CancellationToken.None);

            OkObjectResult okResult = Assert.IsType<OkObjectResult>(actionResult);
            ProducerDashboardResponseDto payload = Assert.IsType<ProducerDashboardResponseDto>(okResult.Value);
            Assert.Equal(expectedProducerId, payload.ProducerId);
            Assert.Equal(4200.50m, payload.Summary.ConfirmedRevenue);
            _metricsServiceMock.Verify(
                service => service.GetProducerDashboardAsync(
                    expectedProducerId,
                    filter,
                    It.IsAny<CancellationToken>()),
                Times.Once);
        }

        /// <summary>
        /// Verifies admin endpoint calls the metrics service and returns 200 OK with global KPIs.
        /// </summary>
        [Fact]
        public async Task TestGetAdminDashboardWithAuthenticatedAdminShouldReturnOk()
        {
            SetAuthenticatedUser(1, "Admin");

            MetricsDateFilterDto filter = new()
            {
                CategoryId = 3
            };

            AdminDashboardResponseDto expected = new()
            {
                Summary = new AdminKpiSummaryDto
                {
                    ConfirmedTransactionVolume = 18500.00m,
                    TotalBatchCount = 12
                }
            };

            _metricsServiceMock
                .Setup(service => service.GetAdminDashboardAsync(filter, It.IsAny<CancellationToken>()))
                .ReturnsAsync(expected);

            IActionResult actionResult = await _controller.GetAdminDashboardAsync(filter, CancellationToken.None);

            OkObjectResult okResult = Assert.IsType<OkObjectResult>(actionResult);
            AdminDashboardResponseDto payload = Assert.IsType<AdminDashboardResponseDto>(okResult.Value);
            Assert.Equal(18500.00m, payload.Summary.ConfirmedTransactionVolume);
            _metricsServiceMock.Verify(
                service => service.GetAdminDashboardAsync(filter, It.IsAny<CancellationToken>()),
                Times.Once);
        }

        /// <summary>
        /// Verifies the producer dashboard action enforces the Producer role via AuthorizeAttribute.
        /// </summary>
        [Fact]
        public void TestGetProducerDashboardWithAuthorizeAttributeShouldRestrictToProducerRole()
        {
            MethodInfo? method = typeof(MetricsController).GetMethod(
                nameof(MetricsController.GetProducerDashboardAsync));

            Assert.NotNull(method);
            AuthorizeAttribute? authorizeAttribute = method!.GetCustomAttribute<AuthorizeAttribute>();
            Assert.NotNull(authorizeAttribute);
            Assert.Equal("Producer", authorizeAttribute!.Roles);
        }

        /// <summary>
        /// Verifies the admin dashboard action restricts access exclusively to administrator roles.
        /// </summary>
        [Fact]
        public void TestGetAdminDashboardWithAuthorizeAttributeShouldRestrictToAdminRoles()
        {
            MethodInfo? method = typeof(MetricsController).GetMethod(
                nameof(MetricsController.GetAdminDashboardAsync));

            Assert.NotNull(method);
            AuthorizeAttribute? authorizeAttribute = method!.GetCustomAttribute<AuthorizeAttribute>();
            Assert.NotNull(authorizeAttribute);
            Assert.Equal("Admin,MasterAdmin", authorizeAttribute!.Roles);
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