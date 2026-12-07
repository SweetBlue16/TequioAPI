using CloudinaryDotNet;
using CloudinaryDotNet.Actions;
using Microsoft.Extensions.Logging;
using Moq;
using Tequio.Infrastructure.Services;
using Xunit;

namespace Tequio.Tests.Files;

public class ImageStorageTest
{
    [Theory]
    [InlineData("https://images.example.test/avatar.png", true)]
    [InlineData("http://images.example.test/avatar.png", false)]
    [InlineData(null, false)]
    public async Task TestUploadWithProviderResponseShouldRequireSecureUrlAndPreventOverwrite(string? url, bool valid)
    {
        var uploads = new Mock<ICloudinaryUploadApi>();
        uploads.Setup(api => api.UploadAsync(It.IsAny<ImageUploadParams>(), null))
            .ReturnsAsync(new ImageUploadResult { SecureUrl = url == null ? null : new Uri(url) });
        var logger = Mock.Of<ILogger<CloudinaryStorageService>>(log => log.IsEnabled(LogLevel.Information));
        var service = new CloudinaryStorageService(uploads.Object, logger);
        using var image = new MemoryStream([1, 2, 3]);

        var result = service.UploadFileAsync(image, "avatar.png");

        if (valid)
            Assert.Equal(url, await result);
        else
            await Assert.ThrowsAsync<InvalidOperationException>(() => result);
        uploads.Verify(api => api.UploadAsync(It.Is<ImageUploadParams>(request =>
            request.UniqueFilename == true && request.Overwrite == false && request.Folder == "tequio-profiles"), null), Times.Once);
    }
}
