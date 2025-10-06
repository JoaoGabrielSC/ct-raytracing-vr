using UnityEngine;
using WebSocketSharp;

public class WebSocketMovement : MonoBehaviour
{
    public float speed = 10.0f;
    public float rotationSpeed = 300.0f;
    WebSocket ws;

    void Start()
    {
        string websocketUrl = "ws://127.0.0.1:8000/ws";
        ws = new WebSocket(websocketUrl);

        ws.OnOpen += (sender, e) => Debug.Log("✅ Conectado ao WebSocket!");
        ws.OnError += (sender, e) => Debug.LogError("❌ Erro no WebSocket: " + e.Message);
        ws.OnClose += (sender, e) => Debug.LogWarning("⚠️ WebSocket fechado: " + e.Reason);

        ws.OnMessage += (sender, e) =>
        {
            Debug.Log("📩 Mensagem recebida: " + e.Data);
            MovementData data = JsonUtility.FromJson<MovementData>(e.Data);
            UpdateObject(data);
        };

        ws.Connect();
    }

    void Update()
    {
        if (ws == null || !ws.IsAlive) return;

        // Movimentação do objeto
        float translation = Input.GetAxis("Vertical") * speed * Time.deltaTime;
        float rotationY = Input.GetAxis("Horizontal") * rotationSpeed * Time.deltaTime;
        float rotationZ = Input.GetAxis("Vertical") * rotationSpeed * Time.deltaTime;

        transform.Translate(0, 0, 0);

        // Aplicar rotação em torno dos eixos X, Y e Z
        transform.Rotate(0, rotationY, rotationZ, Space.Self);

        SendMovement();
    }

    void SendMovement()
    {
        if (ws == null || !ws.IsAlive) return;

        MovementData data = new MovementData
        {
            position_x = transform.position.x,
            position_y = transform.position.y,
            position_z = transform.position.z,
            rotation_x = transform.rotation.eulerAngles.x,
            rotation_y = transform.rotation.eulerAngles.y,
            rotation_z = transform.rotation.eulerAngles.z
        };

        string json = JsonUtility.ToJson(data);
        Debug.Log("📤 Enviando mensagem: " + json);
        ws.Send(json);
    }

    void UpdateObject(MovementData data)
    {
        transform.position = new Vector3(
            data.position_x,
            data.position_y,
            data.position_z
        );
        transform.rotation = Quaternion.Euler(
            data.rotation_x,
            data.rotation_y,
            data.rotation_z);
    }

    void OnDestroy()
    {
        if (ws != null)
        {
            ws.Close();
            ws = null;
        }
    }
}

[System.Serializable]
public class MovementData
{
    public float position_x;
    public float position_y;
    public float position_z;
    public float rotation_x;
    public float rotation_y;
    public float rotation_z;
}
