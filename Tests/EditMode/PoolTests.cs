using System;
using System.Collections.Generic;
using System.Linq;
using EgorLin.Collections.Unsafe;
using NUnit.Framework;

namespace EgorLin.Pools.Tests
{
    public class PoolTests
    {
        private interface IItem { }
        private class Item : IItem, IPoolResettable
        {
            public int Value;
            public void ResetForPool() => Value = 0;
        }
        private sealed class DerivedItem : Item { }
        private sealed class LimitItem { }

        [Test]
        public void ManagedCollectionLeasesIgnoreStaleReturns()
        {
            CheckLease(PoolList<PoolTests>.Spawn, lease => lease.Value, PoolList<PoolTests>.Recycle);
            CheckLease(PoolDictionary<int, PoolTests>.Spawn, lease => lease.Value, PoolDictionary<int, PoolTests>.Recycle);
            CheckLease(PoolHashSet<PoolTests>.Spawn, lease => lease.Value, PoolHashSet<PoolTests>.Recycle);
            CheckLease(PoolStack<PoolTests>.Spawn, lease => lease.Value, PoolStack<PoolTests>.Recycle);
            CheckLease(PoolFastList<PoolTests>.Spawn, lease => lease.Value, PoolFastList<PoolTests>.Recycle);
        }

        [Test]
        public void PinnedCollectionLeasesIgnoreStaleReturns()
        {
            CheckLease(PoolIntHashMap<PoolTests>.Spawn, lease => lease.Value, PoolIntHashMap<PoolTests>.Recycle);
            CheckLease(PoolIntHashSet.Spawn, lease => lease.Value, PoolIntHashSet.Recycle);
        }

        private static void CheckLease<TLease, TCollection>(Func<TLease> spawn, Func<TLease, TCollection> value,
            Action<TLease> recycle) where TLease : struct, IDisposable where TCollection : class
        {
            var old = spawn();
            var copy = old;
            var instance = value(old);
            recycle(old);
            copy.Dispose();

            using var current = spawn();
            Assert.That(value(current), Is.SameAs(instance));
            recycle(copy);
            copy.Dispose();
            using var other = spawn();
            Assert.That(value(other), Is.Not.SameAs(instance));
        }

        [Test]
        public void DefaultPoolsRejectForeignComparersAndOversizedLists()
        {
            var dictionary = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { ["X"] = 1 };
            PoolDictionary<string, int>.Recycle(dictionary);
            var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "X" };
            PoolHashSet<string>.Recycle(set);
            var huge = new List<PoolTests>(8192);
            PoolList<PoolTests>.Recycle(huge);
            PoolList<PoolTests>.Recycle(null);
            PoolList<PoolTests>.Recycle(default);

            using var rentedDictionary = PoolDictionary<string, int>.Spawn();
            rentedDictionary.Add("X", 1);
            Assert.That(rentedDictionary.ContainsKey("x"), Is.False);
            Assert.That(dictionary.Count, Is.Zero);
            using var rentedSet = PoolHashSet<string>.Spawn();
            rentedSet.Add("X");
            Assert.That(rentedSet.Contains("x"), Is.False);
            Assert.That(set.Count, Is.Zero);
            using var rentedList = PoolList<PoolTests>.Spawn();
            Assert.That(rentedList.Value, Is.Not.SameAs(huge));
        }

        [Test]
        public void CollectionPoolsLimitCacheSizeAndReleaseDiscardedPins()
        {
            var rentals = Enumerable.Range(0, 40).Select(_ => PoolList<LimitItem>.Spawn()).ToArray();
            var originals = new HashSet<List<LimitItem>>(rentals.Select(lease => lease.Value));
            foreach (var lease in rentals)
                lease.Dispose();

            var next = Enumerable.Range(0, rentals.Length).Select(_ => PoolList<LimitItem>.Spawn()).ToArray();
            Assert.That(next.Count(lease => originals.Contains(lease.Value)), Is.EqualTo(32));
            foreach (var lease in next)
                lease.Dispose();

            var largeSet = new IntHashSet(8192);
            PoolIntHashSet.Recycle(largeSet);
            Assert.That(largeSet.buckets.data, Is.Null);
            Assert.That(largeSet.slots.data, Is.Null);
        }

        [Test]
        public void PrewarmAndClearKeepFactoryAndAccountForLiveRentals()
        {
            var pool = new PoolInternalBaseNoStackPool(() => new object(), null);
            pool.Prewarm(8);
            Assert.That(pool.CacheCount, Is.EqualTo(8));
            Assert.That(pool.NewAllocatedTotal, Is.EqualTo(8));
            var rentals = Enumerable.Range(0, 8).Select(_ => pool.Spawn()).ToArray();
            Assert.That(rentals.Distinct().Count(), Is.EqualTo(8));
            foreach (var item in rentals.Skip(1))
                pool.Recycle(item);

            pool.ResetStat();
            PoolInternalBaseNoStackPool.Clear();
            Assert.That(pool.CacheCount, Is.Zero);
            Assert.That(pool.NewAllocatedCurrent, Is.EqualTo(1));
            Assert.That(pool.Spawn(), Is.Not.Null);
            pool.Recycle(rentals[0]);
            Assert.That(pool.Spawn(), Is.SameAs(rentals[0]));
        }

        [Test]
        public void ClassPoolsUseExactTypesAndResetOnReturn()
        {
            var item = new Item { Value = 42 };
            var derived = new DerivedItem { Value = 42 };
            PoolClassInterface<IItem>.Recycle(item);
            PoolClassInterface<IItem>.Recycle(derived);
            Assert.That(PoolClassInterface<IItem>.Spawn<Item>(), Is.SameAs(item));
            Assert.That(PoolClassInterface<IItem>.Spawn<DerivedItem>(), Is.SameAs(derived));
            Assert.That(item.Value, Is.Zero);
            Assert.That(derived.Value, Is.Zero);

            Item baseReference = new DerivedItem();
            PoolClassCustom<Item>.Recycle(baseReference);
            Assert.That(PoolClassCustom<Item>.Spawn<Item>(), Is.TypeOf<Item>());
            Assert.That(PoolClassCustom<Item>.Spawn<DerivedItem>(), Is.SameAs(baseReference));
            Assert.Throws<ArgumentException>(() => PoolClassInterface<IItem>.Spawn<object>());
        }
    }
}
