using System;
using System.Collections.Generic;

namespace EgorLin.Pools
{
#if ECS_COMPILE_IL2CPP_OPTIONS
	[Unity.IL2CPP.CompilerServices.Il2CppSetOptionAttribute(Unity.IL2CPP.CompilerServices.Option.NullChecks, false),
	 Unity.IL2CPP.CompilerServices.Il2CppSetOptionAttribute(Unity.IL2CPP.CompilerServices.Option.ArrayBoundsChecks, false),
	 Unity.IL2CPP.CompilerServices.Il2CppSetOptionAttribute(Unity.IL2CPP.CompilerServices.Option.DivideByZeroChecks, false)]
#endif
    public static class PoolStack<T>
    {
        internal static readonly PoolInternalBase Pool = new(() => new Stack<T>(),
            Reset, typeof(Stack<T>), PoolInternalBase.MaxCollectionInstances,
            obj => obj.GetType() == typeof(Stack<T>));

        private static void Reset(object instance)
        {
            var stack = (Stack<T>)instance;
            stack.Clear();
            // Stack<T> does not expose capacity on Unity's .NET Standard profile.
            stack.TrimExcess();
        }

        public static PooledStack<T> Spawn()
        {
            return new PooledStack<T>((Stack<T>) Pool.Spawn());
        }

        public static void Recycle(ref Stack<T> instance)
        {
            var value = instance;
            instance = null;
            Recycle(value);
        }

        public static void Recycle(Stack<T> instance)
        {
            Pool.Recycle(instance);
        }

        public static void Recycle(PooledStack<T> lease)
        {
            lease.Dispose();
        }
    }

    public readonly struct PooledStack<TItem> : IDisposable
    {
        public readonly Stack<TItem> Value;
        private readonly long version;

        public PooledStack(Stack<TItem> value)
        {
            Value = value;
            version = PoolStack<TItem>.Pool.GetLeaseVersion(value);
        }

        public int Count => Value.Count;

        public void Dispose()
        {
            PoolStack<TItem>.Pool.RecycleLease(Value, version);
        }

        public static implicit operator Stack<TItem>(PooledStack<TItem> pooled)
        {
            return pooled.Value;
        }

        public Stack<TItem>.Enumerator GetEnumerator()
        {
            return Value.GetEnumerator();
        }

        public void Push(TItem item)
        {
            Value.Push(item);
        }

        public TItem Pop()
        {
            return Value.Pop();
        }

        public TItem Peek()
        {
            return Value.Peek();
        }
    }
}
