using System;
using System.Collections.Generic;
using UnityEngine;

namespace PixelFrontier.Core
{
    /// <summary>
    /// Zero-allocation static typed event bus for decoupled communication across game systems.
    /// Supports reentrant Subscribe/Unsubscribe calls during Publish and isolates listener exceptions.
    /// </summary>
    public static class EventBus
    {
        private interface IChannel
        {
            void Clear();
        }

        private sealed class Channel<T> : IChannel where T : struct, IGameEvent
        {
            private readonly List<Action<T>> _listeners = new();
            private readonly List<Action<T>> _pendingAdds = new();
            private readonly List<Action<T>> _pendingRemoves = new();
            private int _publishDepth;

            public int Count => _listeners.Count;

            public void Subscribe(Action<T> listener)
            {
                if (listener == null) return;

                if (_publishDepth > 0)
                {
                    _pendingRemoves.Remove(listener);
                    if (!_listeners.Contains(listener) && !_pendingAdds.Contains(listener))
                    {
                        _pendingAdds.Add(listener);
                    }
                    return;
                }

                if (!_listeners.Contains(listener))
                {
                    _listeners.Add(listener);
                }
            }

            public void Unsubscribe(Action<T> listener)
            {
                if (listener == null) return;

                if (_publishDepth > 0)
                {
                    _pendingAdds.Remove(listener);
                    if (_listeners.Contains(listener) && !_pendingRemoves.Contains(listener))
                    {
                        _pendingRemoves.Add(listener);
                    }
                    return;
                }

                _listeners.Remove(listener);
            }

            public void Publish(in T gameEvent)
            {
                if (_listeners.Count == 0 && _pendingAdds.Count == 0)
                {
                    return;
                }

                _publishDepth++;
                try
                {
                    int count = _listeners.Count;
                    for (int i = 0; i < count; i++)
                    {
                        Action<T> listener = _listeners[i];
                        if (_pendingRemoves.Count > 0 && _pendingRemoves.Contains(listener))
                        {
                            continue;
                        }

                        try
                        {
                            listener?.Invoke(gameEvent);
                        }
                        catch (Exception ex)
                        {
                            Debug.LogException(ex);
                        }
                    }
                }
                finally
                {
                    _publishDepth--;
                    if (_publishDepth == 0)
                    {
                        FlushPending();
                    }
                }
            }

            public void Clear()
            {
                _listeners.Clear();
                _pendingAdds.Clear();
                _pendingRemoves.Clear();
                _publishDepth = 0;
            }

            private void FlushPending()
            {
                if (_pendingRemoves.Count > 0)
                {
                    for (int i = 0; i < _pendingRemoves.Count; i++)
                    {
                        _listeners.Remove(_pendingRemoves[i]);
                    }
                    _pendingRemoves.Clear();
                }

                if (_pendingAdds.Count > 0)
                {
                    for (int i = 0; i < _pendingAdds.Count; i++)
                    {
                        Action<T> listener = _pendingAdds[i];
                        if (!_listeners.Contains(listener))
                        {
                            _listeners.Add(listener);
                        }
                    }
                    _pendingAdds.Clear();
                }
            }
        }

        private static class ChannelHolder<T> where T : struct, IGameEvent
        {
            public static readonly Channel<T> Instance = CreateAndRegister();

            private static Channel<T> CreateAndRegister()
            {
                var channel = new Channel<T>();
                RegisteredChannels.Add(channel);
                return channel;
            }
        }

        private static readonly List<IChannel> RegisteredChannels = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            ClearAll();
        }

        public static void Subscribe<T>(Action<T> listener) where T : struct, IGameEvent
        {
            ChannelHolder<T>.Instance.Subscribe(listener);
        }

        public static void Unsubscribe<T>(Action<T> listener) where T : struct, IGameEvent
        {
            ChannelHolder<T>.Instance.Unsubscribe(listener);
        }

        public static void Publish<T>(in T gameEvent) where T : struct, IGameEvent
        {
            ChannelHolder<T>.Instance.Publish(in gameEvent);
        }

        public static int GetSubscriberCount<T>() where T : struct, IGameEvent
        {
            return ChannelHolder<T>.Instance.Count;
        }

        public static void Clear<T>() where T : struct, IGameEvent
        {
            ChannelHolder<T>.Instance.Clear();
        }

        public static void ClearAll()
        {
            for (int i = 0; i < RegisteredChannels.Count; i++)
            {
                RegisteredChannels[i].Clear();
            }
        }
    }
}
