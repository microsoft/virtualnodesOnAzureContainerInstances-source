// Copyright (c) Microsoft Corporation.
// Licensed under the MIT license.

namespace ProxyCri.Tests.Grpc.Services
{
    using Microsoft.VisualStudio.TestTools.UnitTesting;
    using Moq;
    using ProxyCri.ImageResolver.Model;
    using Runtime.V1;
    using System.Threading;
    using System.Threading.Tasks;
    using VirtualCriClient;

    [TestClass]
    public class ImageServiceTests
    {
        private Mock<IServiceContext> mockServiceContext;

        [TestInitialize]
        public void Setup()
        {
            this.mockServiceContext = new Mock<IServiceContext>(MockBehavior.Loose);
            var traceEVents = new TraceEvents();
            this.mockServiceContext.Setup(m => m.TraceEvents).Returns(traceEVents);
            ServiceContext.SetServiceContext(this.mockServiceContext.Object);
        }

        [TestMethod]
        public async Task PullImage_UsesCacheManager_WhenIsImageCacheResource()
        {
            var service = new ProxyCri.Grpc.Services.ImageService();
            var request = new PullImageRequest { SandboxConfig = new PodSandboxConfig() };
            var context = this.CreateServerCallContext();

            this.mockServiceContext.Setup(m => m.ImageCacheManager.IsImageCacheResource(It.IsAny<PodSandboxConfig>())).Returns(true);
            this.mockServiceContext.Setup(m => m.ImageCacheManager.PullImage(request)).ReturnsAsync(new PullImageResponse { ImageRef = "cached" });

            var response = await service.PullImage(request, context);

            Assert.AreEqual("cached", response.ImageRef);
            this.mockServiceContext.Verify(m => m.ImageCacheManager.PullImage(request), Times.Once);
        }

        [TestMethod]
        public async Task PullImage_ResolvesImage_WhenHostResolveImageDisabled()
        {
            var service = new ProxyCri.Grpc.Services.ImageService();
            var request = new PullImageRequest
            {
                Image = new ImageSpec { Image = "original" },
                SandboxConfig = new PodSandboxConfig { Metadata = new PodSandboxMetadata { Uid = Guid.NewGuid().ToString(), Attempt = 0 } }
            };

            var context = this.CreateServerCallContext();

            this.mockServiceContext.Setup(m => m.ImageCacheManager.IsImageCacheResource(It.IsAny<PodSandboxConfig>())).Returns(false);
            this.mockServiceContext.SetupGet(c => c.ServiceConfiguration.HostResolveImageEnabled).Returns(false);
            this.mockServiceContext.SetupGet(c => c.ServiceConfiguration.ACRTrsutedAccessEnabled).Returns(false);
            this.mockServiceContext.SetupGet(c => c.ServiceConfiguration.SkipRecentPulledImagesEnabled).Returns(true);

            this.mockServiceContext.Setup(r => r.ImageResolver.ResolveManifestAsync(
                It.IsAny<ImageNameInfo>(),
                It.IsAny<ImageResolver.RegistryCredentials>(),
                It.IsAny<ImageResolver.Model.OCI.Platform>()))
                .ReturnsAsync(ImageNameInfo.Parse("registry.com/resolved:123"));

            var clientMock = new Mock<IVirtualCriClient>();
            this.mockServiceContext.Setup(f => f.VirtualCriClientFactory.GetSandboxClient(It.IsAny<string>())).Returns(clientMock.Object);
            clientMock.Setup(c => c.PullImage(request, It.IsAny<CancellationToken>()))
                .ReturnsAsync(new PullImageResponse { ImageRef = "registry.com/resolved:123" });

            var response = await service.PullImage(request, context);

            Assert.AreEqual("registry.com/resolved:123", response.ImageRef);
            Assert.AreEqual("registry.com/resolved:123", request.Image.Image);
        }

        [TestMethod]
        public async Task ListImages_ReturnsEmptyResponse()
        {
            var service = new ProxyCri.Grpc.Services.ImageService();
            var response = await service.ListImages(new ListImagesRequest(), this.CreateServerCallContext());
            Assert.IsNotNull(response);
            Assert.AreEqual(0, response.Images.Count);
        }

        [TestMethod]
        public async Task ImageStatus_ReturnsEmptyResponse()
        {
            var service = new ProxyCri.Grpc.Services.ImageService();
            var response = await service.ImageStatus(new ImageStatusRequest(), this.CreateServerCallContext());
            Assert.IsNotNull(response);
        }

        [TestMethod]
        public async Task RemoveImage_ReturnsEmptyResponse()
        {
            var service = new ProxyCri.Grpc.Services.ImageService();
            var response = await service.RemoveImage(new RemoveImageRequest(), this.CreateServerCallContext());
            Assert.IsNotNull(response);
        }

        [TestMethod]
        public async Task ImageFsInfo_ReturnsFilesystemUsage()
        {
            var service = new ProxyCri.Grpc.Services.ImageService();
            var response = await service.ImageFsInfo(new ImageFsInfoRequest(), this.CreateServerCallContext());
            Assert.IsNotNull(response);
            Assert.AreEqual(1, response.ImageFilesystems.Count);
            Assert.AreEqual("/var/lib/kubelet", response.ImageFilesystems[0].FsId.Mountpoint);
        }

        [TestMethod]
        public async Task PullImage_ResolvesImage_WhenBothTrustedAccessAndHostResolveEnabled()
        {
            var service = new ProxyCri.Grpc.Services.ImageService();
            var request = new PullImageRequest
            {
                Image = new ImageSpec { Image = "original" },
                SandboxConfig = new PodSandboxConfig { Metadata = new PodSandboxMetadata { Uid = "uid1", Attempt = 1 } }
            };
            var context = this.CreateServerCallContext();

            this.mockServiceContext.Setup(m => m.ImageCacheManager.IsImageCacheResource(It.IsAny<PodSandboxConfig>())).Returns(false);
            this.mockServiceContext.SetupGet(c => c.ServiceConfiguration.HostResolveImageEnabled).Returns(true);
            this.mockServiceContext.SetupGet(c => c.ServiceConfiguration.ACRTrsutedAccessEnabled).Returns(true);
            this.mockServiceContext.SetupGet(c => c.ServiceConfiguration.SkipRecentPulledImagesEnabled).Returns(true);

            var clientMock = new Mock<IVirtualCriClient>();
            this.mockServiceContext.Setup(f => f.VirtualCriClientFactory.GetSandboxClient(It.IsAny<string>())).Returns(clientMock.Object);
            clientMock.Setup(c => c.PullImage(request, It.IsAny<CancellationToken>()))
                .ReturnsAsync(new PullImageResponse { ImageRef = "original" });

            var response = await service.PullImage(request, context);

            Assert.AreEqual("original", response.ImageRef);
            Assert.AreEqual("true", request.SandboxConfig.Annotations[TestConstants.Annotations.ResolveImage]);
            Assert.AreEqual("True", request.SandboxConfig.Annotations[TestConstants.Annotations.SkipRecentPulledImages]);
        }

        [TestMethod]
        public async Task PullImage_ResolvesImage_WhenOnlyTrustedAccessEnabled()
        {
            var service = new ProxyCri.Grpc.Services.ImageService();
            var request = new PullImageRequest
            {
                Image = new ImageSpec { Image = "original" },
                SandboxConfig = new PodSandboxConfig { Metadata = new PodSandboxMetadata { Uid = "uid2", Attempt = 2 } }
            };
            var context = this.CreateServerCallContext();

            this.mockServiceContext.Setup(m => m.ImageCacheManager.IsImageCacheResource(It.IsAny<PodSandboxConfig>())).Returns(false);
            this.mockServiceContext.SetupGet(c => c.ServiceConfiguration.HostResolveImageEnabled).Returns(false);
            this.mockServiceContext.SetupGet(c => c.ServiceConfiguration.ACRTrsutedAccessEnabled).Returns(true);
            this.mockServiceContext.SetupGet(c => c.ServiceConfiguration.SkipRecentPulledImagesEnabled).Returns(true);

            var clientMock = new Mock<IVirtualCriClient>();
            this.mockServiceContext.Setup(f => f.VirtualCriClientFactory.GetSandboxClient(It.IsAny<string>())).Returns(clientMock.Object);
            clientMock.Setup(c => c.PullImage(request, It.IsAny<CancellationToken>()))
                .ReturnsAsync(new PullImageResponse { ImageRef = "original" });

            var response = await service.PullImage(request, context);

            Assert.AreEqual("original", response.ImageRef);
            Assert.AreEqual("true", request.SandboxConfig.Annotations[TestConstants.Annotations.ResolveImage]);
            Assert.AreEqual("True", request.SandboxConfig.Annotations[TestConstants.Annotations.SkipRecentPulledImages]);
        }

        [TestMethod]
        public async Task PullImage_ResolvesImage_WhenOnlyHostResolveEnabled()
        {
            var service = new ProxyCri.Grpc.Services.ImageService();
            var request = new PullImageRequest
            {
                Image = new ImageSpec { Image = "original" },
                SandboxConfig = new PodSandboxConfig { Metadata = new PodSandboxMetadata { Uid = "uid3", Attempt = 3 } }
            };
            var context = this.CreateServerCallContext();

            this.mockServiceContext.Setup(m => m.ImageCacheManager.IsImageCacheResource(It.IsAny<PodSandboxConfig>())).Returns(false);
            this.mockServiceContext.SetupGet(c => c.ServiceConfiguration.HostResolveImageEnabled).Returns(true);
            this.mockServiceContext.SetupGet(c => c.ServiceConfiguration.ACRTrsutedAccessEnabled).Returns(false);
            this.mockServiceContext.SetupGet(c => c.ServiceConfiguration.SkipRecentPulledImagesEnabled). Returns(true);

            var clientMock = new Mock<IVirtualCriClient>();
            this.mockServiceContext.Setup(f => f.VirtualCriClientFactory.GetSandboxClient(It.IsAny<string>())).Returns(clientMock.Object);
            clientMock.Setup(c => c.PullImage(request, It.IsAny<CancellationToken>()))
                .ReturnsAsync(new PullImageResponse { ImageRef = "original" });

            var response = await service.PullImage(request, context);

            Assert.AreEqual("original", response.ImageRef);
            Assert.AreEqual("true", request.SandboxConfig.Annotations[TestConstants.Annotations.ResolveImage]);
            Assert.AreEqual("True", request.SandboxConfig.Annotations[TestConstants.Annotations.SkipRecentPulledImages]);
        }

        [TestMethod]
        public async Task PullImage_ResolvesImage_WhenNeitherTrustedAccessNorHostResolveEnabled()
        {
            var service = new ProxyCri.Grpc.Services.ImageService();
            var request = new PullImageRequest
            {
                Image = new ImageSpec { Image = "original" },
                SandboxConfig = new PodSandboxConfig { Metadata = new PodSandboxMetadata { Uid = "uid4", Attempt = 4 } }
            };
            var context = this.CreateServerCallContext();

            this.mockServiceContext.Setup(m => m.ImageCacheManager.IsImageCacheResource(It.IsAny<PodSandboxConfig>())).Returns(false);
            this.mockServiceContext.SetupGet(c => c.ServiceConfiguration.HostResolveImageEnabled).Returns(false);
            this.mockServiceContext.SetupGet(c => c.ServiceConfiguration.ACRTrsutedAccessEnabled).Returns(false);
            this.mockServiceContext.SetupGet(c => c.ServiceConfiguration.SkipRecentPulledImagesEnabled).Returns(true);

            this.mockServiceContext.Setup(r => r.ImageResolver.ResolveManifestAsync(
                It.IsAny<ImageNameInfo>(),
                It.IsAny<ImageResolver.RegistryCredentials>(),
                It.IsAny<ImageResolver.Model.OCI.Platform>()))
                .ReturnsAsync(ImageNameInfo.Parse("registry.com/resolved:456"));

            var clientMock = new Mock<IVirtualCriClient>();
            this.mockServiceContext.Setup(f => f.VirtualCriClientFactory.GetSandboxClient(It.IsAny<string>())).Returns(clientMock.Object);
            clientMock.Setup(c => c.PullImage(request, It.IsAny<CancellationToken>()))
                .ReturnsAsync(new PullImageResponse { ImageRef = "registry.com/resolved:456" });

            var response = await service.PullImage(request, context);

            Assert.AreEqual("registry.com/resolved:456", response.ImageRef);
            Assert.AreEqual("registry.com/resolved:456", request.Image.Image);
            Assert.AreEqual("false", request.SandboxConfig.Annotations[TestConstants.Annotations.ResolveImage]);
            Assert.AreEqual("True", request.SandboxConfig.Annotations[TestConstants.Annotations.SkipRecentPulledImages]);
        }
    }
}
