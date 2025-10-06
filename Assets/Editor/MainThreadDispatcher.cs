namespace MyGame  // Escolha um nome relevante
{
    using System;
    using System.Collections.Generic;
    using UnityEngine;

    public class MainThreadDispatcher : MonoBehaviour
    {
        private static readonly Queue<Action> _executionQueue = new Queue<Action>();

        private void Update()
        {
            while (_executionQueue.Count > 0)
            {
                Action action = _executionQueue.Dequeue();
                action?.Invoke();
            }
        }

        public static void RunOnMainThread(Action action)
        {
            lock (_executionQueue)
            {
                _executionQueue.Enqueue(action);
            }
        }
    }
}
