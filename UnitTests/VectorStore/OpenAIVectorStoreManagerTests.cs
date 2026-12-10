#nullable enable

using NUnit.Framework;
using Shouldly;
using System;
using System.IO;
using System.Threading.Tasks;
using VecTool.VectorStore.OpenAI;

namespace VecTool.UnitTests.VectorStore
{
    /// <summary>
    /// Offline tests: every case fails before any OpenAI API call is made.
    /// </summary>
    [TestFixture]
    public class OpenAIVectorStoreManagerTests
    {
        private const string FakeApiKey = "sk-test-not-a-real-key";

        [TestCase(null)]
        [TestCase("")]
        [TestCase("   ")]
        public void Constructor_ShouldThrowWhenApiKeyMissing(string? apiKey)
        {
            var ex = Should.Throw<ArgumentException>(() => new OpenAIVectorStoreManager(apiKey!));
            ex.ParamName.ShouldBe("apiKey");
        }

        [Test]
        public void Constructor_ShouldSucceedWithApiKey()
        {
            using var manager = new OpenAIVectorStoreManager(FakeApiKey);
            manager.ShouldBeAssignableTo<IVectorStoreProvider>();
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("   ")]
        public async Task CreateVectorStoreAsync_ShouldThrowWhenNameMissing(string? name)
        {
            using var manager = new OpenAIVectorStoreManager(FakeApiKey);

            var ex = await Should.ThrowAsync<ArgumentException>(() => manager.CreateVectorStoreAsync(name!));
            ex.ParamName.ShouldBe("name");
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("   ")]
        public async Task UploadFileAsync_ShouldThrowWhenVectorStoreIdMissing(string? vectorStoreId)
        {
            using var manager = new OpenAIVectorStoreManager(FakeApiKey);

            var ex = await Should.ThrowAsync<ArgumentException>(() => manager.UploadFileAsync(vectorStoreId!, "file.md"));
            ex.ParamName.ShouldBe("vectorStoreId");
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("   ")]
        public async Task UploadFileAsync_ShouldThrowWhenFilePathMissing(string? filePath)
        {
            using var manager = new OpenAIVectorStoreManager(FakeApiKey);

            var ex = await Should.ThrowAsync<ArgumentException>(() => manager.UploadFileAsync("vs_123", filePath!));
            ex.ParamName.ShouldBe("filePath");
        }

        [Test]
        public async Task UploadFileAsync_ShouldThrowWhenFileDoesNotExist()
        {
            using var manager = new OpenAIVectorStoreManager(FakeApiKey);
            var missingPath = Path.Combine(Path.GetTempPath(), $"vectool-missing-{Guid.NewGuid():N}.md");

            var ex = await Should.ThrowAsync<FileNotFoundException>(() => manager.UploadFileAsync("vs_123", missingPath));
            ex.FileName.ShouldBe(missingPath);
        }

        [Test]
        public async Task Methods_ShouldThrowAfterDispose()
        {
            var manager = new OpenAIVectorStoreManager(FakeApiKey);
            manager.Dispose();

            await Should.ThrowAsync<ObjectDisposedException>(() => manager.CreateVectorStoreAsync("store"));
            await Should.ThrowAsync<ObjectDisposedException>(() => manager.UploadFileAsync("vs_123", "file.md"));
            await Should.ThrowAsync<ObjectDisposedException>(() => manager.ListVectorStoresAsync());
        }

        [Test]
        public void Dispose_ShouldBeIdempotent()
        {
            var manager = new OpenAIVectorStoreManager(FakeApiKey);

            manager.Dispose();
            Should.NotThrow(() => manager.Dispose());
        }
    }
}
