/// <summary>
/// Generic object pool using a Queue. Reduces GC pressure by reusing instances
/// of frequently spawned objects (bullets, effects, enemies).
/// Usage: create a typed pool, call PreWarm to fill it, then Get/Return during play.
/// </summary>
using System;
using System.Collections.Generic;
using UnityEngine;

namespace TankSandbox.Utilities
{
    public class ObjectPool<T> where T : Component
    {
        private readonly Queue<T> _pool = new Queue<T>();
        private readonly Func<T> _factory;
        private readonly Action<T> _onGet;
        private readonly Action<T> _onReturn;
        private readonly Transform _parent;

        public int CountInactive => _pool.Count;

        public ObjectPool(Func<T> factory, Action<T> onGet = null, Action<T> onReturn = null, Transform parent = null)
        {
            _factory = factory ?? throw new ArgumentNullException(nameof(factory));
            _onGet = onGet;
            _onReturn = onReturn;
            _parent = parent;
        }

        /// <summary>Creates <paramref name="count"/> instances up front to avoid runtime allocations.</summary>
        public void PreWarm(int count)
        {
            for (int i = 0; i < count; i++)
            {
                T obj = _factory();
                obj.gameObject.SetActive(false);
                if (_parent != null) obj.transform.SetParent(_parent);
                _pool.Enqueue(obj);
            }
        }

        /// <summary>Returns an available instance, creating one if the pool is empty.</summary>
        public T Get()
        {
            T obj = _pool.Count > 0 ? _pool.Dequeue() : _factory();
            obj.gameObject.SetActive(true);
            _onGet?.Invoke(obj);
            return obj;
        }

        /// <summary>Returns an instance to the pool and deactivates it.</summary>
        public void Return(T obj)
        {
            if (obj == null) return;
            _onReturn?.Invoke(obj);
            obj.gameObject.SetActive(false);
            if (_parent != null) obj.transform.SetParent(_parent);
            _pool.Enqueue(obj);
        }

        /// <summary>Destroys all pooled instances.</summary>
        public void Clear()
        {
            while (_pool.Count > 0)
            {
                T obj = _pool.Dequeue();
                if (obj != null) UnityEngine.Object.Destroy(obj.gameObject);
            }
        }
    }
}
