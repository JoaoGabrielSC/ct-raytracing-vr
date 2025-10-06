using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using WebSocketSharp;
using System;
using System.Collections;
using System.Collections.Generic;


public static class MainThreadDispatcher
{
    // Fila para armazenar ações que precisam ser executadas na thread principal
    private static readonly Queue<Action> _executionQueue = new Queue<Action>();

    // Método para adicionar ações na fila
    public static void Enqueue(Action action)
    {
        lock (_executionQueue)
        {
            _executionQueue.Enqueue(action);
        }
    }

    // Método para processar as ações na thread principal
    public static void Update()
    {
        lock (_executionQueue)
        {
            // Executa todas as ações na fila
            while (_executionQueue.Count > 0)
            {
                var action = _executionQueue.Dequeue();
                action.Invoke();
            }
        }
    }
}



public class MenuManager : MonoBehaviour
{
    public InputField roomInput, enterInput;
    public Button createButton, enterButton, loadDatasetButton;
    public GameObject loadingPanel;
    private WebSocket ws;
    private bool isDatasetLoading = false;
    public Text errorText;

    void Start()
    {
        if (enterButton != null)
            enterButton.onClick.AddListener(EnterRoom);

        if (createButton != null)
            createButton.onClick.AddListener(CreateRoom);

        ConnectWebSocket();
    }

    void ConnectWebSocket()
    {
        if (ws != null && ws.IsAlive) return;

        ws = new WebSocket("ws://127.0.0.1:8000/ws");
        ws.OnOpen += (sender, e) => Debug.Log("✅ Conectado ao WebSocket!");
        ws.OnMessage += (sender, e) => HandleServerMessage(e.Data);
        ws.Connect();
    }

    void CreateRoom()
    {

        Debug.Log("Criando sala");

        string roomName = roomInput.text.Trim();

        if (roomName.Length == 0)
        {
            errorText.text = "⚠️ Nome da sala não pode estar vazio!";
            errorText.gameObject.SetActive(true);
            StartCoroutine(ShakeInput(roomInput));
            return;
        }

        if (string.IsNullOrEmpty(roomName))
        {
            Debug.LogError("❌ Nome da sala não pode estar vazio!");
            return;
        }

        if (ws == null || !ws.IsAlive) ConnectWebSocket();

        Debug.Log($"🛠 Criando sala: {roomName}");
        RoomMessage message = new RoomMessage("CREATE", roomName, "");
        ws.Send(JsonUtility.ToJson(message));
    }

    void EnterRoom()
    {
        if (ws == null || !ws.IsAlive) ConnectWebSocket();

        Debug.Log($"🔑 Entrando na sala: {roomInput.text}");
        RoomMessage message = new RoomMessage("ENTER", enterInput.text, "");
        ws.Send(JsonUtility.ToJson(message));
    }

    void LoadDataset()
    {
        if (isDatasetLoading) return;
        isDatasetLoading = true;
        loadingPanel.SetActive(true);

        if (ws == null || !ws.IsAlive) ConnectWebSocket();
        RoomMessage message = new RoomMessage("LOAD_DATASET", "", "");
        ws.Send(JsonUtility.ToJson(message));
    }

    void HandleServerMessage(string message)
    {
        try
        {
            Debug.Log($"📥 Mensagem recebida do servidor: {message}");
            ServerResponse response = JsonUtility.FromJson<ServerResponse>(message);

            if (response.status == "CREATE_OK" || response.status == "ENTER_OK")
            {
                // Enfileira a ação de trocar de cena para a thread principal
                MainThreadDispatcher.Enqueue(() => SceneManager.LoadScene("school/DemoScene/all_objects"));
            }
            else if (response.status == "ENTER_ERROR")
            {
                MainThreadDispatcher.Enqueue(() => Debug.Log("⚠️ Sala não existe."));
            }
            else if (response.status == "LOAD_SUCCESS")
            {
                MainThreadDispatcher.Enqueue(() =>
                {
                    Debug.Log("✅ Dataset carregado com sucesso!");
                    isDatasetLoading = false;
                    loadingPanel.SetActive(false);
                    SceneManager.LoadScene("datasetScene");
                });
            }
            else if (response.status == "LOAD_ERROR")
            {
                MainThreadDispatcher.Enqueue(() =>
                {
                    Debug.LogError("❌ Erro ao carregar dataset.");
                    isDatasetLoading = false;
                    loadingPanel.SetActive(false);
                });
            }
        }
        catch (Exception ex)
        {
            MainThreadDispatcher.Enqueue(() =>
            {
                Debug.LogError($"❌ Erro ao processar resposta: {ex.Message}");
                isDatasetLoading = false;
                loadingPanel.SetActive(false);
            });
        }
    }


    void Update()
    {
        MainThreadDispatcher.Update(); // Verifica e executa as ações na thread principal
    }

    IEnumerator LoadSceneCoroutine(string sceneName)
    {
        yield return null;
        SceneManager.LoadScene(sceneName);
    }

    [Serializable]
    public class RoomMessage
    {
        public string action;
        public string room;
        public string extra;

        public RoomMessage(string action, string room, string extra)
        {
            this.action = action;
            this.room = room;
            this.extra = extra;
        }
    }

    IEnumerator ShakeInput(InputField input)
    {
        Vector3 startPos = input.transform.position;
        float duration = 0.2f;
        float strength = 10f;

        for (float t = 0; t < duration; t += Time.deltaTime)
        {
            float shake = Mathf.Sin(t * 50) * strength;
            input.transform.position = startPos + new Vector3(shake, 0, 0);
            yield return null;
        }

        input.transform.position = startPos;
    }

    [Serializable]
    public class ServerResponse
    {
        public string status;
        public string data = "";
    }
}
