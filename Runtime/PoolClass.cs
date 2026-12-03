using System;
using System.Collections.Generic;

namespace EgorLin.Pools
{
    public interface IPoolResettable
    {
        void ResetForPool();
    }

#if ECS_COMPILE_IL2CPP_OPTIONS
	[Unity.IL2CPP.CompilerServices.Il2CppSetOptionAttribute(Unity.IL2CPP.CompilerServices.Option.NullChecks, false),
	 Unity.IL2CPP.CompilerServices.Il2CppSetOptionAttribute(Unity.IL2CPP.CompilerServices.Option.ArrayBoundsChecks, false),
	 Unity.IL2CPP.CompilerServices.Il2CppSetOptionAttribute(Unity.IL2CPP.CompilerServices.Option.DivideByZeroChecks, false)]
#endif
    public static class PoolClass<T> where T : class, new()
    {
        public static readonly PoolInternalBase Pool = new(() => new T(), ClassPoolReset.Reset, typeof(T));

        public static T Spawn()
        {
            return (T) Pool.Spawn();
        }

        public static void Recycle(ref T instance)
        {
            var value = instance;
            instance = null;
            Recycle(value);
        }

        public static void Recycle(T instance)
        {
            Pool.Recycle(instance);
        }
    }
    
#if ECS_COMPILE_IL2CPP_OPTIONS
	[Unity.IL2CPP.CompilerServices.Il2CppSetOptionAttribute(Unity.IL2CPP.CompilerServices.Option.NullChecks, false),
	 Unity.IL2CPP.CompilerServices.Il2CppSetOptionAttribute(Unity.IL2CPP.CompilerServices.Option.ArrayBoundsChecks, false),
	 Unity.IL2CPP.CompilerServices.Il2CppSetOptionAttribute(Unity.IL2CPP.CompilerServices.Option.DivideByZeroChecks, false)]
#endif
    public static class PoolClassInterface<T> where T : class
    {
        private static readonly ClassPoolsByType Pools = new();

        public static TReal Spawn<TReal>() where TReal : class, new()
        {
            if (!typeof(T).IsAssignableFrom(typeof(TReal)))
                throw new ArgumentException($"{typeof(TReal)} must be assignable to {typeof(T)}.");

            return Pools.Spawn<TReal>();
        }

        public static void Recycle(ref T instance)
        {
            var value = instance;
            instance = null;
            Recycle(value);
        }

        public static void Recycle(T instance)
        {
            Pools.Recycle(instance);
        }
    }
    
#if ECS_COMPILE_IL2CPP_OPTIONS
	[Unity.IL2CPP.CompilerServices.Il2CppSetOptionAttribute(Unity.IL2CPP.CompilerServices.Option.NullChecks, false),
	 Unity.IL2CPP.CompilerServices.Il2CppSetOptionAttribute(Unity.IL2CPP.CompilerServices.Option.ArrayBoundsChecks, false),
	 Unity.IL2CPP.CompilerServices.Il2CppSetOptionAttribute(Unity.IL2CPP.CompilerServices.Option.DivideByZeroChecks, false)]
#endif
    public static class PoolClassCustom<T> where T : class
    {
        private static readonly ClassPoolsByType Pools = new();

        public static TCustom Spawn<TCustom>() where TCustom : class, T, new()
        {
            return Pools.Spawn<TCustom>();
        }

        public static void Recycle<TCustom>(TCustom instance) where TCustom : class, T
        {
            Pools.Recycle(instance);
        }
    }
    
#if ECS_COMPILE_IL2CPP_OPTIONS
	[Unity.IL2CPP.CompilerServices.Il2CppSetOptionAttribute(Unity.IL2CPP.CompilerServices.Option.NullChecks, false),
	 Unity.IL2CPP.CompilerServices.Il2CppSetOptionAttribute(Unity.IL2CPP.CompilerServices.Option.ArrayBoundsChecks, false),
	 Unity.IL2CPP.CompilerServices.Il2CppSetOptionAttribute(Unity.IL2CPP.CompilerServices.Option.DivideByZeroChecks, false)]
#endif
    public static class PoolClassMainThread<T> where T : class, new()
    {
        private static readonly PoolInternalBaseNoStackPool Pool = new(() => new T(), ClassPoolReset.Reset);

        public static T Spawn()
        {
            return (T) Pool.Spawn();
        }

        public static void Recycle(ref T instance)
        {
            var value = instance;
            instance = null;
            Recycle(value);
        }

        public static void Recycle(T instance)
        {
            Pool.Recycle(instance);
        }
    }

    internal static class ClassPoolReset
    {
        internal static void Reset(object instance)
        {
            if (instance is IPoolResettable resettable)
                resettable.ResetForPool();
        }
    }

    internal sealed class ClassPoolsByType
    {
        private readonly Dictionary<Type, PoolInternalBase> pools = new();

        private PoolInternalBase GetPool(Type type)
        {
#if MULTITHREAD_SUPPORT
            lock (pools)
#endif
            {
                if (!pools.TryGetValue(type, out var pool))
                {
                    pools.Add(type, pool = new PoolInternalBase(null, ClassPoolReset.Reset, type));
                }

                return pool;
            }
        }

        internal T Spawn<T>() where T : class, new()
        {
            var pool = GetPool(typeof(T));
            pool.SetFactoryIfMissing(() => new T());
            return (T)pool.Spawn();
        }

        internal void Recycle(object instance)
        {
            if (instance != null)
                GetPool(instance.GetType()).Recycle(instance);
        }
    }
}
