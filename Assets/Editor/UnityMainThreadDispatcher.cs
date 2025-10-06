using System;
using System.Collections.Concurrent;
using System.Threading.Tasks;
using UnityEngine;

public class UnityMainThreadDispatcher : MonoBehaviour
{
    private static UnityMainThreadDispatcher _instance;
    private readonly ConcurrentQueue<Action> _actions = new ConcurrentQueue<Action>();

    // Singleton instance
    public static UnityMainThreadDispatcher Instance
    {
        get
        {
            if (_instance == null)
            {
                // Create a new GameObject to host the dispatcher
                var go = new GameObject("UnityMainThreadDispatcher");
                _instance = go.AddComponent<UnityMainThreadDispatcher>();
                DontDestroyOnLoad(go); // Ensure it persists across scene changes
            }
            return _instance;
        }
    }

    // Update is called once per frame
    private void Update()
    {
        // Execute all actions in the queue
        while (_actions.TryDequeue(out var action))
        {
            action();
        }
    }

    // Enqueue an action to be executed on the main thread
    public void Enqueue(Action action)
    {
        if (action == null)
        {
            throw new ArgumentNullException(nameof(action));
        }
        _actions.Enqueue(action);
    }

    // Enqueue an action and return a Task that completes when the action is executed
    public Task EnqueueAsync(Action action)
    {
        var tcs = new TaskCompletionSource<bool>();
        Enqueue(() =>
        {
            try
            {
                action();
                tcs.SetResult(true); // Mark the task as completed
            }
            catch (Exception ex)
            {
                tcs.SetException(ex); // Propagate any exceptions
            }
        });
        return tcs.Task;
    }
}
