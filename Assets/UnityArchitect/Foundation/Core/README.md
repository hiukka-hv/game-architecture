# Core

Engine-independent building blocks every other package depends on: modules, a small dependency-injection container, the
application lifetime, safe event raising and cancellation helpers. Core has no reference to Unity or to any other
UnityArchitect package.

## Build an application

An application is a set of modules. Each module declares the modules it needs and registers its own services; the
builder orders modules by those dependencies, never by registration order.

```csharp
public interface IGreeter
{
    string Greet(string name);
}

internal sealed class Greeter : IGreeter
{
    public string Greet(string name) => $"Hello, {name}";
}

public sealed class GreetingModule : IModule
{
    public IReadOnlyList<Type> Dependencies => Array.Empty<Type>();

    public void ConfigureServices(ServiceCollection services)
    {
        services.AddSingleton<IGreeter, Greeter>();
    }
}

var builder = new ApplicationBuilder();
builder.Modules.Add(new GreetingModule());
IApplication application = builder.Build();

string text = application.Services.GetRequiredService<IGreeter>().Greet("world");

await application.ShutdownAsync();
application.Dispose();
```

`Build` fails with an actionable message when a module is registered twice, depends on a module that is missing, or
takes part in a dependency cycle. A failed build seals the builder, so partial configuration is never reused.

## Services

- `AddSingleton` and `AddTransient` register a type, an instance or a factory. A constructor is chosen by the container and
  every parameter is resolved as a required service.
- `AddSingletonToCollection` and `AddTransientToCollection` register several implementations of one service; resolve them
  with `GetServices<T>()` (registration order).
- `ReplaceSingleton` (a type, an instance or a factory) puts a singleton in place of a service another installer
  registered. The service must already be registered as a single service, and it can be replaced once; replacing a
  collection service, an unregistered one or a second time throws. A game replaces from its installer's
  `ReplaceServices` ([Shell README](../../../Game/Shell/README.md#replacing-core-or-template-logic)).
- Optional services use `provider.GetService<T>()`, which returns `null` when nothing is registered. A module that can run
  without a service (for example `ILogService`) should use it instead of `GetRequiredService`.
- The container owns the disposables it creates and disposes them in reverse creation order. Instances you register
  directly are not disposed by the container. A transient registration must not return an `IDisposable`; register a
  factory service and dispose what it creates.
- Resolution runs under one lock and factories execute while it is held. A factory must not wait for another thread that
  resolves services, and must not wait for Unity main-thread work.
- A failed resolution removes the singletons it created and disposes them; cleanup failures are reported together with the
  original error.

## Shutdown

Register an `IApplicationShutdownHandler` for work that must finish before disposal. Handlers run in reverse registration
order. A handler that still owns retryable cleanup implements `IShutdownCleanupState`; `ShutdownAsync` then reports the
failure and can be called again. `Dispose` is rejected while shutdown is running or cleanup is pending, so a started
application must await `ShutdownAsync` first.

```csharp
internal sealed class SaveFlusher : IApplicationShutdownHandler
{
    public Task ShutdownAsync(CancellationToken cancellationToken = default) => FlushAsync(cancellationToken);
}

services.AddSingletonToCollection<IApplicationShutdownHandler, SaveFlusher>();
```

## Raising events safely

`SafeEventInvoker.InvokeSafely` calls every subscriber in order and keeps going when one throws, so a faulty observer
cannot stop the others or corrupt the owner's state. Failures go to the optional `onError` argument, otherwise to
`SafeEventInvoker.DefaultErrorReporter`; while that is `null` they are swallowed. The Unity bootstrap sets it to the
console. Pass `isStopped` when the owner can be disposed during a callback.

```csharp
public event Action<int> ScoreChanged;

private void NotifyScoreChanged(int score)
{
    SafeEventInvoker.InvokeSafely(ScoreChanged, score);
}
```

The invocation list is copied on every call, so per-frame paths should keep direct invocation.

## Waiting without cancelling the work

`TaskCancellation.WaitForCallerAsync(task, cancellationToken)` lets one caller stop waiting while the shared task keeps
running for the others. Use it when several callers share one operation (for example one initialization) and one caller's
cancellation must not cancel it. `onAbandoned` receives the task so a later fault can still be observed.

## Debug pages and lifecycle contracts

`DebugPage`, its controls and `IDebugPageProvider` describe runtime debug UI without referencing Unity; a Unity package
renders them. `IScopeLifecycleParticipant` lets a component take part in scope enter and exit.

## Editor

`Editor/PackageManagement` installs the packages a module declares in its `package-requirements.json` (see its README).
