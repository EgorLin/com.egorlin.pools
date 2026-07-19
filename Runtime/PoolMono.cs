#if UNITY_6000_3_OR_NEWER
using System.Collections.Generic;
using UnityEngine;

namespace EgorLin.Pools
{
    public static class PoolMono<T> where T : Component
    {
        private static readonly Dictionary<T, Stack<T>> mapPrefabInstances = new();
        private static readonly Dictionary<T, T> instanceToPrefab = new();
        
        static PoolMono()
        {
            PoolMonoResetRegistry.Register(Clear);
        }

        private static void Clear()
        {
            mapPrefabInstances.Clear();
            instanceToPrefab.Clear();
        }
        
        public static T Spawn(T prefab, Transform parent = null)
        {
            if (!mapPrefabInstances.TryGetValue(prefab, out var stack))
            {
                mapPrefabInstances[prefab] = stack = new Stack<T>();
            }

            var instance = stack.Count > 0 ? stack.Pop() : Object.Instantiate(prefab);

            instance.transform.SetParent(parent, false);

            instanceToPrefab[instance] = prefab;

            return instance;
        }
        
        public static T Spawn(T prefab, Transform parent, Vector3 position)
        {
            var instance = Spawn(prefab, parent);
            
            if (instance.transform is RectTransform rectTransform)
            {
                rectTransform.localPosition = Vector3.zero;
                rectTransform.anchoredPosition = position;
            }
            else
            {
                instance.transform.localPosition = position;
            }
            
            return instance;
        }

        public static T Spawn(T prefab, Transform parent, Vector3 position, Quaternion rotation)
        {
            var instance = Spawn(prefab, parent);
            
            if (instance.transform is RectTransform rectTransform)
            {
                rectTransform.localPosition = Vector3.zero;
                rectTransform.localRotation = rotation;
                rectTransform.anchoredPosition = position;
            }
            else
            {
                instance.transform.SetLocalPositionAndRotation(position, rotation);
            }
            
            return instance;
        }

        public static void Recycle(T instance)
        {
            if (!instanceToPrefab.TryGetValue(instance, out var prefab))
            {
                Object.Destroy(instance);
                return;
            }

            var isUI = instance.transform is RectTransform;
            instance.transform.SetParent(isUI ? PoolMonoParent.RootUI : PoolMonoParent.Root, false);

            if (!mapPrefabInstances.TryGetValue(prefab, out var stack))
            {
                stack = new Stack<T>();
                mapPrefabInstances[prefab] = stack;
            }

            stack.Push(instance);
        }
    }
}
#endif