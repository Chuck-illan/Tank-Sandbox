/// <summary>
/// Static publish/subscribe event bus. The ONLY permitted channel for cross-system
/// communication — no system should hold a direct reference to another unrelated system.
/// Events are plain structs defined in Scripts/Core/Events/.
/// </summary>
using System;
using System.Collections.Generic;
using UnityEngine;

namespace TankSandbox.Core
{
    public static class EventBus
    {
        private static readonly Dictionary<Type, Delegate> _subscribers = new Dictionary<Type, Delegate>();

        /// <summary>Subscribe to events of type <typeparamref name="T"/>.</summary>
        public static void Subscribe<T>(Action<T> handler)
        {
            var type = typeof(T);
            if (_subscribers.TryGetValue(type, out var existing))
                _subscribers[type] = Delegate.Combine(existing, handler);
            else
                _subscribers[type] = handler;
        }

        /// <summary>Unsubscribe from events of type <typeparamref name="T"/>.</summary>
        public static void Unsubscribe<T>(Action<T> handler)
        {
            var type = typeof(T);
            if (_subscribers.TryGetValue(type, out var existing))
            {
                var updated = Delegate.Remove(existing, handler);
                if (updated == null)
                    _subscribers.Remove(type);
                else
                    _subscribers[type] = updated;
            }
        }

        /// <summary>
        /// Publishes an event to all current subscribers of type <typeparamref name="T"/>.
        /// Exceptions in individual handlers are caught and logged so one bad handler
        /// cannot block others.
        /// </summary>
        public static void Publish<T>(T eventData)
        {
            var type = typeof(T);
            if (!_subscribers.TryGetValue(type, out var del)) return;

            if (del is Action<T> action)
            {
                foreach (Action<T> handler in action.GetInvocationList())
                {
                    try { handler(eventData); }
                    catch (Exception e)
                    {
                        Debug.LogError($"[EventBus] Exception in handler for {type.Name}: {e}");
                    }
                }
            }
        }

        /// <summary>Removes all subscribers — call between scenes to avoid stale references.</summary>
        public static void Clear()
        {
            _subscribers.Clear();
        }
    }
}
