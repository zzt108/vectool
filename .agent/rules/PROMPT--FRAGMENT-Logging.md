# PROMPT-FRAGMENT-Logging.md

## Unified Logging Standards

**Version:** 1.1
**Date:** 2026-01-04
**Status:** ACTIVE

***

## Framework

- **Library:** LogCtx (NLog-native with Microsoft.Extensions.Logging compatibility)
- **Primary API:** `ILogger<T>` dependency injection
- **Structured Logging:** SEQ via NLog.config
- **Documentation:** See `LogCtx/.doc/` folder for complete reference

***

## Core Patterns

### 1. Dependency Injection

```csharp
using Microsoft.Extensions.Logging;
using LogCtxShared;

public class MyService
{
    private readonly ILogger<MyService> _logger;

    public MyService(ILogger<MyService> logger)
    {
        _logger = logger;
    }
}
```


### 2. Scoped Context (replaces old LogCtx.Set)

```csharp
using Props p = _logger.SetContext()
    .Add("OrderId", orderId)
    .Add("CustomerId", customerId);
{
    _logger.LogInformation("Processing order");
    // All logs within this scope include OrderId and CustomerId and CTXSTRACE
}
```


### 3. Operation Context (convenience helper)

```csharp
using (_logger.SetOperationContext(
    operationName: "ProcessOrder",
    ("OrderId", orderId),
    ("CustomerId", customerId)))
{
    _logger.LogInformation("Operation started");
    // Automatic operation-scoped correlation
}
```


### 4. Exception Logging

```csharp
using Props p = _logger.SetContext()
    .Add("Operation", "Work");
{
    try
    {
        DoWork();
    }
    catch (Exception ex)
    {
        // Context is preserved within the using scope
        _logger.LogError(ex, "Work failed");
        throw; // Rethrow to preserve stack trace
    }
}
```


### 5. Nested Scopes

```csharp
using Props p = _logger.SetContext()
    .Add("Operation", "Import");
{
    _logger.LogInformation("Import started");

    foreach (var record in records)
    {
        // Inner scope builds on existing props, inherits Operation
        p = _logger.SetContext(p)
            .Add("RecordId", record.Id);

        _logger.LogInformation("Processing record");
    }

    _logger.LogInformation("Import finished");
}
```


***

## Configuration

### NLog.config for SEQ

```xml
<?xml version="1.0" encoding="utf-8" ?>
<nlog xmlns="http://www.nlog-project.org/schemas/NLog.xsd"
      xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance"
      autoReload="true"
      throwConfigExceptions="true">

  <variable name="seqUrl" value="http://localhost:5341" />

  <targets async="true">
    <target xsi:type="Seq" name="seq" serverUrl="${var:seqUrl}">
      <!-- BeginScope properties are automatically captured -->
      <property name="MachineName" value="${machinename}" />
      <property name="ProcessId" value="${processid}" />
      <property name="ThreadId" value="${threadid}" />
    </target>

    <target xsi:type="Console" name="console" />
  </targets>

  <rules>
    <logger name="*" minlevel="Trace" writeTo="seq" />
    <logger name="*" minlevel="Debug" writeTo="console" />
  </rules>
</nlog>
```


### MAUI Setup (MauiProgram.cs)

```csharp
using LogCtxShared;
using Microsoft.Extensions.Logging;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();

        // Configure NLog with SEQ
        builder.Logging.AddNLogLogging(
            builder.Configuration,
            seqUrl: "http://10.0.2.2:5341", // Android emulator host loopback
            apiKey: null,
            nlogConfigFileName: "NLog.config");

        // Register services
        builder.Services.AddSingleton<MyService>();

        return builder.Build();
    }
}
```


***

## Context Keys (Standard Properties)

LogCtx automatically adds these properties to every log:


| Key | Description | Example |
| :-- | :-- | :-- |
| `CTX_FILE` | Source file name | `OrderService.cs` |
| `CTX_LINE` | Source line number | `42` |
| `CTX_METHOD` | Method name | `ProcessOrder` |
| `CTX_SRC` | Compact source location | `OrderService.ProcessOrder.42` |
| `CTX_STRACE` | Filtered stack trace | `OrderService.ProcessOrder...` |

Query in SEQ:

```text
CTX_STRACE like '%OrderService%'
OrderId = 123 and CustomerId = 456
```


***

## Migration from OLD LogCtx

### Before (OLD LogCtx API)

```csharp
using var log = new CtxLogger();
log.Ctx.Set(new Props().Add("Key", value));
log.Info("Message");
log.Dispose();
```


### After (NEW LogCtx API)

```csharp
private readonly ILogger<MyService> _logger;

public MyService(ILogger<MyService> logger)
{
    _logger = logger;
}

using Props p = _logger.SetContext()
    .Add("Key", value);
{
    _logger.LogInformation("Message");
}
```


***

## Testing

```csharp
using Microsoft.Extensions.Logging;
using NUnit.Framework;
using LogCtxShared;

[TestFixture]
public class MyServiceTests
{
    private ILogger<MyService> _logger = null!;

    [SetUp]
    public void Setup()
    {
        var factory = MauiSetup.CreateLoggerFactory(
            seqUrl: "http://localhost:5341");
        _logger = factory.CreateLogger<MyService>();
    }

    [Test]
    public void TestWithContext()
    {
        using Props p = _logger.SetContext()
            .Add("TestId", 123);
        {
            _logger.LogInformation("Test action");
            // Verify in SEQ or test logs
        }
    }
}
```


***

## References

**Complete Documentation:**

- `LogCtx/.doc/API-REFERENCE-v2.md` – Full API surface
- `LogCtx/.doc/MIGRATION-GUIDE-v2.md` – Migration guide
- `LogCtx/.doc/MIGRATION-EXAMPLES.md` – Before/after examples
- `LogCtx/.doc/MAUI-SAMPLES.md` – Complete MAUI sample app

**SEQ:**

- Install: `docker run -d --name seq -e ACCEPT_EULA=Y -p 5341:80 datalust/seq:latest`
- Access: http://localhost:5341

***

## Usage in Prompts

**Reference this fragment:**

```markdown
## Logging
> See: **PROMPT-FRAGMENT-Logging.md**

### Project-Specific Notes
[Only project-specific overrides or additional context]
```


***

**Version History:**

- 1.1 (2026-01-04) – Updated for thread-safe Props + nested SetContext
- 1.0 (2025-12-13) – Initial unified fragment based on LogCtx NEW API

***