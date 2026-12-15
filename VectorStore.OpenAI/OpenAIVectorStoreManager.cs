#nullable enable

using LogCtxShared;
using Microsoft.Extensions.Logging;
using OpenAI;
using VecTool.Configuration.Logging;
using OpenAI.VectorStores;

namespace VecTool.VectorStore.OpenAI
{
    /// <summary>
    /// Manages OpenAI Vector Store operations (create, upload, list).
    /// Ported from branch 4-71-restore_docx_PDF_and_OpenAI_functionality to the master code base (ILogger via AppLogger + LogCtx scopes).
    /// Not wired to the UI yet.
    /// </summary>
    public sealed class OpenAIVectorStoreManager : IVectorStoreProvider, IDisposable
    {
        private const string AssistantsPurpose = "assistants";

        private static readonly ILogger log = AppLogger.For<OpenAIVectorStoreManager>();
        private readonly OpenAIClient client;
        private bool disposed;

        public OpenAIVectorStoreManager(string apiKey)
        {
            if (string.IsNullOrWhiteSpace(apiKey))
            {
                var ex = new ArgumentException("OpenAI API key is required.", nameof(apiKey));
                log.LogError(ex, "Missing OpenAI API key");
                throw ex;
            }

            client = new OpenAIClient(new OpenAIAuthentication(apiKey));

            log.LogDebug("OpenAI Vector Store Manager initialized");
        }

        public async Task<string> CreateVectorStoreAsync(string name)
        {
            ThrowIfDisposed();
            ThrowIfNullOrWhiteSpace(name, nameof(name), "Vector store name is required.");

            using var ctx = log.SetContext()
                .Add("operation", "createVectorStore")
                .Add("storeName", name);

            try
            {
                log.LogInformation("Creating vector store");

                var request = new CreateVectorStoreRequest(name);
                var response = await client.VectorStoresEndpoint.CreateVectorStoreAsync(request).ConfigureAwait(false);

                if (response == null || string.IsNullOrWhiteSpace(response.Id))
                {
                    throw new InvalidOperationException("OpenAI returned null or empty vector store ID.");
                }

                log.LogInformation($"Vector store created with ID {response.Id}");
                return response.Id;
            }
            catch (Exception ex)
            {
                log.LogError(ex, "Failed to create vector store");
                throw;
            }
        }

        public async Task<bool> UploadFileAsync(string vectorStoreId, string filePath)
        {
            ThrowIfDisposed();
            ThrowIfNullOrWhiteSpace(vectorStoreId, nameof(vectorStoreId), "Vector store ID is required.");
            ThrowIfNullOrWhiteSpace(filePath, nameof(filePath), "File path is required.");

            using var ctx = log.SetContext()
                .Add("operation", "uploadFile")
                .Add("vectorStoreId", vectorStoreId)
                .Add("filePath", filePath);

            if (!File.Exists(filePath))
            {
                var ex = new FileNotFoundException("File not found", filePath);
                log.LogError(ex, "Upload file not found");
                throw ex;
            }

            try
            {
                log.LogInformation("Uploading file to vector store");

                // Step 1: upload the file to the OpenAI Files API.
                var fileResponse = await client.FilesEndpoint
                    .UploadFileAsync(filePath, AssistantsPurpose)
                    .ConfigureAwait(false);

                if (fileResponse == null || string.IsNullOrWhiteSpace(fileResponse.Id))
                {
                    throw new InvalidOperationException("OpenAI returned null or empty file ID.");
                }

                log.LogInformation($"File uploaded to OpenAI with ID {fileResponse.Id}");

                // Step 2: attach the file to the vector store (OpenAI chunks and embeds it server-side).
                var attachResponse = await client.VectorStoresEndpoint
                    .CreateVectorStoreFileAsync(vectorStoreId, fileResponse.Id)
                    .ConfigureAwait(false);

                if (attachResponse == null)
                {
                    log.LogWarning("File uploaded but attach response was null");
                    return false;
                }

                log.LogInformation($"File {fileResponse.Id} attached to vector store with status {attachResponse.Status}");
                return true;
            }
            catch (Exception ex)
            {
                log.LogError(ex, "Failed to upload file");
                throw;
            }
        }

        public async Task<List<VectorStoreInfo>> ListVectorStoresAsync()
        {
            ThrowIfDisposed();

            using var ctx = log.SetContext()
                .Add("operation", "listVectorStores");

            try
            {
                log.LogInformation("Listing vector stores");

                var response = await client.VectorStoresEndpoint.ListVectorStoresAsync().ConfigureAwait(false);

                if (response?.Items == null)
                {
                    log.LogWarning("No vector stores found or null response");
                    return new List<VectorStoreInfo>();
                }

                var stores = response.Items
                    .Select(vs => new VectorStoreInfo
                    {
                        Id = vs.Id,
                        Name = vs.Name ?? "Unnamed",
                        CreatedAt = DateTimeOffset.FromUnixTimeSeconds(vs.CreatedAtUnixTimeSeconds).UtcDateTime,
                        FileCount = vs.FileCounts?.Total ?? 0
                    })
                    .ToList();

                log.LogInformation($"Retrieved {stores.Count} vector stores");
                return stores;
            }
            catch (Exception ex)
            {
                log.LogError(ex, "Failed to list vector stores");
                throw;
            }
        }

        public void Dispose()
        {
            if (disposed) return;

            client.Dispose();
            disposed = true;
            log.LogDebug("OpenAI Vector Store Manager disposed");
        }

        private void ThrowIfDisposed() => ObjectDisposedException.ThrowIf(disposed, this);

        private static void ThrowIfNullOrWhiteSpace(string? value, string paramName, string message)
        {
            if (!string.IsNullOrWhiteSpace(value)) return;

            var ex = new ArgumentException(message, paramName);
            log.LogError(ex, message);
            throw ex;
        }
    }
}
