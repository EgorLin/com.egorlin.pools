# Pools

Reusable pools for collections, ordinary classes, and Unity components. The main goal is to avoid creating and discarding objects on every frame: rent an instance, use it, then return it.

The package uses `com.egorlin.collections` and the built-in `com.unity.ugui` package (the UI root created by `PoolMono` needs `Canvas`).

## Installation

Add the packages to `Packages/manifest.json`:

```json
{
  "dependencies": {
    "com.egorlin.collections": "https://github.com/egorlin/com.egorlin.collections.git#master",
    "com.egorlin.pools": "https://github.com/egorlin/com.egorlin.pools.git#master",
    "com.unity.ugui": "2.0.0"
  }
}
```

For reproducible builds, replace `#master` with a release tag or a full commit hash. The package targets Unity 6000.3.

## What's inside

### Collection pools

- `PoolList<T>`
- `PoolDictionary<TKey, TValue>`
- `PoolHashSet<T>`
- `PoolStack<T>`
- `PoolFastList<T>`
- `PoolIntHashMap<TValue>`
- `PoolIntHashSet`

Each pool returns a `Pooled*` struct: a temporary lease. Use it with `using`:

```csharp
using var list = PoolList<int>.Spawn();
list.Add(1);
```

Returning a collection clears it instead of destroying it. The cache is bounded, so a pool does not grow forever. Repeated or stale returns cannot give the same instance to two owners.

### Class pools

- `PoolClass<T>` — a pool for classes with a parameterless constructor.
- `PoolClassInterface<T>` and `PoolClassCustom<T>` — pools for multiple implementations; instances are separated by their actual runtime type.
- `PoolClassMainThread<T>` — the main-thread variant.

Classes can implement `IPoolResettable` to receive `ResetForPool()` before being rented again. Without that interface, the object state is not reset automatically.

### Unity component pool

- `PoolMono<T>` — a pool for prefabs and components.

`PoolMono<T>.Spawn` rents an instance and `Recycle` returns it. `SpawnLease` configures a component before activation and provides a safe handle for delayed returns:

```csharp
var lease = PoolMono<ParticleSystem>.SpawnLease(prefab, parent, particle =>
{
    particle.transform.localPosition = Vector3.zero;
});
// ...
lease.TryRecycle();
```

The pool tracks repeated and stale returns, skips destroyed objects, limits the number of inactive instances per prefab, and can clear them with `ClearInactive`.

### Infrastructure

- `PoolInternalBase` and `PoolInternalBaseNoStackPool` — base cache implementations.
- `PoolMonoParent` — the shared inactive root for components.
- `PoolMonoResetRegistry` — resets static caches when Play Mode starts.

## How it differs from ordinary pools and `new`

- **Reuse instead of allocations.** Collections and components are reused, which reduces GC pressure and `Instantiate`/`Destroy` calls.
- **Lease semantics instead of ownership.** `Pooled*` and `PoolMono.SpawnLease` make the lifetime explicit and allow safe returns from delayed code.
- **Cleanup on return.** Collection pools clear their contents instead of handing the next caller an object with leftover state.
- **Bounded cache.** Unlike a static `Stack<T>`, a pool does not keep an unlimited number of objects after a peak.
- **Type and prefab separation.** Class pools keep implementations separate, and `PoolMono` keeps a separate cache per prefab.
- **Unity lifecycle awareness.** `PoolMono` applies parenting and pose before activation, handles `OnEnable`/`OnDisable`, and ignores destroyed instances.
- **Not a replacement for `UnityEngine.Pool`.** For standard `List`, `HashSet`, or `Dictionary`, `UnityEngine.Pool` is often enough. This package adds versioned leases, class pools, and a more advanced component pool.

## Usage notes

- The pools are not thread-safe by default. `PoolMono` and Unity objects must be used on the main thread.
- A pool does not reset arbitrary component or class state. Reset it yourself, implement `IPoolResettable`, or configure it through `SpawnLease`.
- Do not keep a reference to an object after returning it.
- The cache is bounded, so some objects may be destroyed instead of being retained after a peak.

## License

MIT License

Copyright (c) 2026 EgorLin

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
