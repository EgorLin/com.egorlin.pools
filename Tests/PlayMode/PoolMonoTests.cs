using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;
using Pool = EgorLin.Pools.PoolMono<EgorLin.Pools.Tests.PoolMonoProbe>;

namespace EgorLin.Pools.Tests
{
    public class PoolMonoTests
    {
        private GameObject root;
        private GameObject prefabObject;
        private PoolMonoProbe prefab;

        [SetUp]
        public void SetUp()
        {
            root = new GameObject("Pool test root");
            prefabObject = new GameObject("Pool test prefab");
            prefab = prefabObject.AddComponent<PoolMonoProbe>();
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            PoolMonoProbe.Enabled = null;
            PoolMonoProbe.Disabled = null;
            Pool.ClearInactive();
            Object.Destroy(root);
            Object.Destroy(prefabObject);
            yield return null;
        }

        [Test]
        public void PoseAndConfigurationAreVisibleOnFirstAndReusedActivation()
        {
            var position = new Vector3(1, 2, 3);
            var expectedRotation = Quaternion.Euler(0, 45, 0);
            Vector3 observed = default;
            Quaternion rotation = default;
            Transform parent = null;
            PoolMonoProbe.Enabled = probe =>
            {
                observed = probe.transform.localPosition;
                rotation = probe.transform.localRotation;
                parent = probe.transform.parent;
            };
            var instance = Pool.Spawn(prefab, root.transform, position, expectedRotation);
            Assert.That(observed, Is.EqualTo(position));
            Assert.That(Quaternion.Angle(rotation, expectedRotation), Is.LessThan(0.01f));
            Assert.That(parent, Is.SameAs(root.transform));
            Pool.Recycle(instance);

            var configured = new Vector3(4, 5, 6);
            using var lease = Pool.SpawnLease(prefab, root.transform, probe =>
            {
                Assert.That(probe.gameObject.activeSelf, Is.False);
                probe.transform.localPosition = configured;
            });
            Assert.That(lease.Value, Is.SameAs(instance));
            Assert.That(observed, Is.EqualTo(configured));
        }

        [Test]
        public void ReentrantReturnsAndStaleLeasesDoNotCorruptRentals()
        {
            PoolMonoProbe first = null;
            PoolMonoProbe.Enabled = probe =>
            {
                first = probe;
                Pool.Recycle(probe);
            };
            Assert.Throws<InvalidOperationException>(() => Pool.Spawn(prefab, root.transform));
            PoolMonoProbe.Enabled = null;
            PoolMonoProbe.Disabled = Pool.Recycle;

            var old = Pool.SpawnLease(prefab, root.transform);
            Assert.That(old.Value, Is.SameAs(first));
            Assert.That(old.TryRecycle(), Is.True);
            Assert.That(old.TryRecycle(), Is.False);
            Pool.Recycle(old.Value);
            using var current = Pool.SpawnLease(prefab, root.transform);
            Assert.That(current.Value, Is.SameAs(first));
            Assert.That(old.TryRecycle(), Is.False);
            using var other = Pool.SpawnLease(prefab, root.transform);
            Assert.That(other.Value, Is.Not.SameAs(first));
        }

        [UnityTest]
        public IEnumerator DestroyedEntriesAreSkippedAndInactiveCleanupIsScoped()
        {
            var cached = Pool.Spawn(prefab, root.transform);
            Pool.Recycle(cached);
            Object.Destroy(cached.gameObject);
            yield return null;

            var replacement = Pool.Spawn(prefab, root.transform);
            Assert.That(replacement != null, Is.True);
            var active = Pool.Spawn(prefab, root.transform);
            var otherSource = new GameObject("Other prefab");
            otherSource.transform.SetParent(root.transform, false);
            var otherPrefab = otherSource.AddComponent<PoolMonoProbe>();
            var other = Pool.Spawn(otherPrefab, root.transform);
            Pool.Recycle(replacement);
            Pool.Recycle(other);
            Pool.ClearInactive(prefab);
            yield return null;

            Assert.That(replacement == null, Is.True);
            Assert.That(active != null, Is.True);
            Assert.That(Pool.Spawn(otherPrefab, root.transform), Is.SameAs(other));
            Pool.Recycle(null);
            Pool.Recycle(replacement);
            Assert.Throws<ArgumentNullException>(() => Pool.Spawn(replacement));
            Pool.Recycle(prefab);
            Assert.That(prefab != null, Is.True);
        }

        [UnityTest]
        public IEnumerator ExcessReturnsDestroyWholeGameObjects()
        {
            var rentals = Enumerable.Range(0, Pool.MaxInactivePerPrefab + 1)
                .Select(_ => Pool.Spawn(prefab, root.transform)).ToArray();
            var objects = rentals.Select(item => item.gameObject).ToArray();
            foreach (var item in rentals)
                Pool.Recycle(item);
            yield return null;

            Assert.That(objects.Count(item => item != null), Is.EqualTo(Pool.MaxInactivePerPrefab));
        }

        [UnityTest]
        public IEnumerator ReturnAfterPrefabDestructionRetiresTheInstance()
        {
            var source = new GameObject("Temporary prefab");
            source.transform.SetParent(root.transform, false);
            var temporaryPrefab = source.AddComponent<PoolMonoProbe>();
            var instance = Pool.Spawn(temporaryPrefab, root.transform);
            var instanceObject = instance.gameObject;
            Object.Destroy(source);
            yield return null;

            Pool.Recycle(instance);
            Assert.That(instanceObject.activeSelf, Is.False);
            yield return null;

            Assert.That(instanceObject == null, Is.True);
        }
    }
}
