# ![AsyncKeyedLock](https://raw.githubusercontent.com/MarkCiliaVincenti/AsyncKeyedLock/master/logo32.png)&nbsp;AsyncKeyedLock
[![GitHub Workflow Status](https://img.shields.io/github/actions/workflow/status/MarkCiliaVincenti/AsyncKeyedLock/dotnet.yml?branch=master&logo=github&style=flat)](https://actions-badge.atrox.dev/MarkCiliaVincenti/AsyncKeyedLock/goto?ref=master) [![NuGet](https://img.shields.io/nuget/v/AsyncKeyedLock?label=NuGet&logo=nuget&style=flat)](https://www.nuget.org/packages/AsyncKeyedLock) [![NuGet](https://img.shields.io/nuget/dt/AsyncKeyedLock?logo=nuget&style=flat)](https://www.nuget.org/packages/AsyncKeyedLock) [![Codacy Grade](https://img.shields.io/codacy/grade/315c3d5a06a441bda26ffd88e705fa63?style=flat)](https://app.codacy.com/gh/MarkCiliaVincenti/AsyncKeyedLock/dashboard) [![Codecov](https://img.shields.io/codecov/c/github/MarkCiliaVincenti/AsyncKeyedLock?label=coverage&logo=codecov&style=flat)](https://app.codecov.io/gh/MarkCiliaVincenti/AsyncKeyedLock)

An asynchronous .NET library that allows you to lock based on a key (keyed semaphores), limiting concurrent threads sharing the same key to a specified number, with optional pooling for reducing memory allocations.

For example, suppose you were processing financial transactions, but while working on one account you wouldn't want to concurrently process a transaction for the same account. Of course, you could just add a normal lock, but then you can only process one transaction at a time. If you're processing a transaction for account A, you may want to also be processing a separate transaction for account B. That's where AsyncKeyedLock comes in: it allows you to lock but only if the key matches.

The library uses two very different methods for keyed locking.

- [`AsyncKeyedLocker<TKey>`](https://github.com/MarkCiliaVincenti/AsyncKeyedLock/wiki/How-to-use-AsyncKeyedLocker) uses an underlying `ConcurrentDictionary` that's cleaned up after use. This means that even if you have a million accounts, you only need semaphores for the accounts currently in use. Object pooling allows you to reuse these semaphores.
- [`StripedAsyncKeyedLocker<TKey>`](https://github.com/MarkCiliaVincenti/AsyncKeyedLock/wiki/How-to-use-StripedAsyncKeyedLocker) uses a technique called striped locking. A fixed number of semaphores are created up front and the hashcode of the key determines which one to use. This saves you the bookkeeping involved in using a dictionary, but occasionally two different keys could end up sharing the same semaphore.

A simple non-keyed lock is also available through [`AsyncNonKeyedLocker`](https://github.com/MarkCiliaVincenti/AsyncKeyedLock/wiki/How-to-use-AsyncNonKeyedLocker). All three lockers use `SemaphoreSlim` and support both synchronous and asynchronous locking.

## Installation and usage
Install [AsyncKeyedLock from NuGet](https://www.nuget.org/packages/AsyncKeyedLock).

```shell
dotnet add package AsyncKeyedLock
```

### Asynchronous keyed locking in C#
```csharp
private static readonly AsyncKeyedLocker<string> _asyncKeyedLocker = new();

…

using (await _asyncKeyedLocker.LockAsync("test123"))
{
    …
}
```

**Make sure you use the same instance of the locker** for all the requests which need to lock against each other. If you're using [dependency injection](https://github.com/MarkCiliaVincenti/AsyncKeyedLock/wiki/How-to-use-AsyncKeyedLocker#dependency-injection) you'd normally register the locker as a singleton.

### Timeouts and cancellation
What if you'd only like to wait up to 100 milliseconds for the lock? Here's how you could implement this in a class, with the added option of cancelling the wait by means of a `CancellationToken`.

```csharp
    private static readonly AsyncKeyedLocker<string> _asyncKeyedLocker = new();
private const int _timeout = 100;

…

using (var releaser = await _asyncKeyedLocker.LockOrNullAsync("test123", _timeout))
{
    if (releaser is not null)
    {
        …
    }
}
```

If the wait times out, `LockOrNullAsync` returns `null`. If the wait is cancelled, an `OperationCanceledException` is thrown. The 100 milliseconds apply to acquiring the lock. The transaction itself can take considerably longer.

You can also use `TryLockAsync` to have the library call an `Action` or a `Func<Task>` if the lock is acquired. The synchronous equivalents are `Lock`, `LockOrNull` and `TryLock`. Have a look at the [examples in the wiki](https://github.com/MarkCiliaVincenti/AsyncKeyedLock/wiki/How-to-use-AsyncKeyedLocker#locking).

### Conditional locking
You can also use `ConditionalLock` and `ConditionalLockAsync` with all three lockers. This is particularly useful in the case of recursion. In the following example only the first call acquires the lock. The recursive calls are made whilst the first call still holds it.

```csharp
using AsyncKeyedLock;

using var locker = new AsyncKeyedLocker<string>();
double factorial = await FactorialAsync(5);

async Task<double> FactorialAsync(int number, bool isFirst = true)
{
    using (await locker.ConditionalLockAsync("test123", isFirst))
    {
        if (number == 0)
        {
            return 1;
        }

        return number * await FactorialAsync(number - 1, false);
    }
}
```

See also [how to use conditional locking when processing a batch of transactions](https://github.com/MarkCiliaVincenti/AsyncKeyedLock/wiki/How-to-use-AsyncKeyedLocker#conditional-locking).

For more help with `AsyncKeyedLocker`, or for examples with `StripedAsyncKeyedLocker` or `AsyncNonKeyedLocker` (for simple, non-keyed locking), please [take a look at our wiki](https://github.com/MarkCiliaVincenti/AsyncKeyedLock/wiki).

## Pooling change in v7.0.0
Prior to AsyncKeyedLock 7.0.0, pooling was disabled by default. Since v7.0.0, `AsyncKeyedLocker` uses a pool size of 20 and an initial fill of 1. This doesn't limit you to processing 20 different keys concurrently. To disable pooling, set `PoolSize` to 0 in `AsyncKeyedLockOptions`. Read more about [pooling](https://github.com/MarkCiliaVincenti/AsyncKeyedLock/wiki/How-to-use-AsyncKeyedLocker#pooling).

## Non-generic constructor removal in v8.0.0
As of v8.0.0 the non-generic `AsyncKeyedLocker` has been removed. If you were using it, please switch to `AsyncKeyedLocker<object>` or, preferably, specify the type of your key.

## Benchmarks
This library has been extensively benchmarked against several other options. [Our benchmarks](https://github.com/MarkCiliaVincenti/AsyncKeyedLock/wiki/Benchmarks) run publicly and transparently on GitHub Actions.

## Known issues
For a list of known issues, please check out our [wiki](https://github.com/MarkCiliaVincenti/AsyncKeyedLock/wiki/Known-Issues).

## Credits
Check out our [list of contributors](https://github.com/MarkCiliaVincenti/AsyncKeyedLock/blob/master/CONTRIBUTORS.md)!
