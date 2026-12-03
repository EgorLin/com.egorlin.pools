# Pools

The package uses `com.egorlin.collections` version `1.0.1` and the built-in `com.unity.ugui` package (the UI root created by `PoolMono` needs `Canvas`). If you install packages from Git rather than a scoped registry, declare both Git packages explicitly in the project's `Packages/manifest.json`. Use `https://github.com/egorlin/com.egorlin.collections.git#1.0.1` for Collections. Local development can use a `file:` dependency in the project manifest instead.

## Collection leases

Use the returned `Pooled*` value with `using`, or pass the lease itself to `Recycle`. Copies refer to the same rental: repeated returns are ignored, including after the collection has been rented again. The collection exposed through `Value`, implicit conversion, or `data` is only valid until that rental is returned. `Recycle` with a bare collection reference cannot identify an older rental.

Each closed collection pool keeps at most 32 inactive instances with capacity up to 4096 elements. `Stack<T>` drops its backing array on return because Unity's .NET Standard API does not expose its capacity. Externally supplied dictionaries and sets with non-default equality comparers are cleared but never cached. `FastList<T>` restores its default comparer on return. Do not separately dispose collections owned by a lease.

## Class pools

`PoolClassInterface<T>` and `PoolClassCustom<T>` keep separate buckets by exact runtime type. Classes implementing `IPoolResettable` have `ResetForPool()` called before they can be rented again. Classes without that interface keep their state; the caller must reset whatever the next user expects. If reset throws, the object is discarded and the exception is propagated.

Use `PoolClassMainThread<T>` on the main thread. Other managed pools also require external serialization unless compiled with `MULTITHREAD_SUPPORT`; this define protects pool operations, but does not make rented objects thread-safe. Factories and reset methods execute synchronously within the pool's operation. `Prewarm(n)` fills the cache up to at least `n` when the factory supplies valid objects and the configured capacity allows it. Clearing a cache drops inactive instances and preserves the factory and outstanding rentals. Diagnostics can read `CacheCount` and the `PoolInternalBase.List` snapshot. `NewAllocatedCurrent` counts factory-created objects until the pool explicitly discards them. `ResetStat()` resets per-pool period counters without changing this count or the lifetime totals.

## Unity component pools

Call `PoolMono<T>` on Unity's main thread in Play Mode. `Spawn` applies the parent and any requested local pose while the instance is inactive, then restores the prefab's `activeSelf`. An inactive parent still prevents `OnEnable`. Use `SpawnLease(prefab, parent, configure)` to configure a component before activation and to retain a versioned return handle for asynchronous work:

```csharp
var lease = PoolMono<ParticleSystem>.SpawnLease(prefab, parent, item =>
{
    item.transform.localPosition = Vector3.zero;
});
// When this rental finishes, including from delayed code:
lease.TryRecycle();
```

The configuration callback runs with the intended parent and before activation. It may also run before a new component's `Awake`; it must not activate, destroy, or return the component. A synchronous `Recycle` from `OnEnable` during spawn is deferred until activation finishes, then spawn reports cancellation via `InvalidOperationException`. Repeated or unowned returns are ignored. `Recycle(component)` remains available for synchronous callers but cannot distinguish an old rental; retain the lease when a return may be delayed.

The pool does not reset gameplay state, scale, or transform properties not explicitly passed to `Spawn`. Reset those before returning the instance, or configure them in `SpawnLease`. At most `MaxInactivePerPrefab` instances are kept for each prefab. `ClearInactive(prefab)` destroys that prefab's inactive instances; `ClearInactive()` does so for all prefabs of the closed `PoolMono<T>`. Both leave outstanding rentals usable.

To run the package's regression tests in Unity Test Runner, add `com.egorlin.pools` to the project's `testables` array.
