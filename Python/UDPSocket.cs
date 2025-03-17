/*
Created by Youssef Elashry to allow two-way communication between Python3 and Unity to send and receive strings

Feel free to use this in your individual or commercial projects BUT make sure to reference me as: Two-way communication between Python 3 and Unity (C#) - Y. T. Elashry
It would be appreciated if you send me how you have used this in your projects (e.g. Machine Learning) at youssef.elashry@gmail.com

Use at your own risk
Use under the Apache License 2.0

Modified by: 
Youssef Elashry 12/2020 (replaced obsolete functions and improved further - works with Python as well)
Based on older work by Sandra Fang 2016 - Unity3D to MATLAB UDP communication - [url]http://msdn.microsoft.com/de-de/library/bb979228.aspx#ID0E3BAC[/url]

Modified by @sharl16 (3/2025) to work for a multiplayer implementation on Car Mechanic Simulator 2021.
*/

using UnityEngine;
using System.Collections;
using System;
using System.Text;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using JetBrains.Annotations;
using System.Linq;

public class UDPSocket : MonoBehaviour
{
    public static UDPSocket Instance { get; private set; } // A signleton in order to get global access to UDPSocket class

    [HideInInspector] public bool isTxStarted = false;

    [SerializeField] string IP = "127.0.0.1"; // local host
    [SerializeField] int rxPort = 8000; // port to receive data from Python on
    [SerializeField] int txPort = 8001; // port to send data to Python on

    // Create necessary UdpClient objects
    UdpClient client;
    IPEndPoint remoteEndPoint;
    Thread receiveThread; // Receiving Thread

    // CMS Online
    GameObject playerObject;
    Vector3 playerPosition;

    public void SendData(string message) // Use to send data to Python
    {
        try
        {
            byte[] data = Encoding.UTF8.GetBytes(message);
            client.Send(data, data.Length, remoteEndPoint);
        }
        catch (Exception err)
        {
            print(err.ToString());
        }
    }

    void Awake()
    {
        // Create remote endpoint (to Matlab) 
        remoteEndPoint = new IPEndPoint(IPAddress.Parse(IP), txPort);

        // Create local client
        client = new UdpClient(rxPort);

        // local endpoint define (where messages are received)
        // Create a new thread for reception of incoming messages
        receiveThread = new Thread(new ThreadStart(ReceiveData));
        receiveThread.IsBackground = true;
        receiveThread.Start();

        // Initialize (seen in comments window)
        print("UDP Comms Initialised");
    }

    // Receive data, update packets received
    private void ReceiveData()
    {
        while (true)
        {
            try
            {
                IPEndPoint anyIP = new IPEndPoint(IPAddress.Any, 0);
                byte[] data = client.Receive(ref anyIP);
                string text = Encoding.UTF8.GetString(data);
                print(text);
                ProcessInput(text);
            }
            catch (Exception err)
            {
                print(err.ToString());
            }
        }
    }

    private void ProcessInput(string input)
    {
        if (!isTxStarted) // First data arrived so tx started
        {
            isTxStarted = true;
        }

        // Input from ReceiveData() is processed here.

        // ==========================================

        // SessionType:
        string decodedOpCode = input.Substring(0, 4);

        if (decodedOpCode == "0004")   // OP 0004: Set host gameobject position to
        {
            // Separate Position from Input
            string positionString = input.Substring(input.IndexOf(':') + 1);

            Debug.Log($"Input: {input}");
            Debug.Log($"positionString: {positionString}");

            string[] positionComponents = positionString.Split(',');
            positionComponents = positionComponents.Select(component => component.Replace(',', '.')).ToArray();

            Debug.Log($"Position Components{positionComponents}");

            // Ensure correct float parsing
            float x = float.Parse(positionComponents[0], System.Globalization.CultureInfo.InvariantCulture);
            Debug.Log(x);
            float y = float.Parse(positionComponents[1], System.Globalization.CultureInfo.InvariantCulture);
            Debug.Log(y);   
            float z = float.Parse(positionComponents[2], System.Globalization.CultureInfo.InvariantCulture);
            Debug.Log(z);

            // Assemble Vector3 and check if scaling is needed
            Vector3 position = new Vector3(x, y, z);
            print(position);

            // You might need to scale down the position if it’s too large or adjust based on game logic
            // Example: position /= 1000f; // Scaling factor if needed

            HostPlayerPosition = position;
            return;
        }

        if (input == "Set session as server.") // Server
        {
            if (sessionType != "Not Set")
            {
                Debug.Log($"sessionType is already set to {sessionType}. Cannot set Session to {input}.");
                SendData($"Failed to set sessionType: sessionType is already set to {sessionType}. Cannot set Session to {input}.");
                return;
            }
            sessionType = "Server";
            Debug.Log($"Set sessionType to {sessionType}, session acting as Server");
            SendData("Sucessfully set sessionType to Server");
            return;
        }

        Debug.Log($"Data: '{input}' could not be processed: Unknown Input.");

        // ==========================================
    }

    //Prevent crashes - close clients and threads properly!
    void OnDisable()
    {
        if (receiveThread != null)
            receiveThread.Abort();

        client.Close();
    }

    // Additional Logic for CMS Online.

    GameObject HostPlayerObject;
    GameObject ClientPlayerObject;

    public string sessionType = "Not Set";

    Vector3 HostPlayerPosition;

    void GeneratePlayerGameObject()
    {
        HostPlayerObject = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        HostPlayerObject.transform.position = playerObject.transform.position;
        HostPlayerObject.transform.rotation = playerObject.transform.rotation;
        HostPlayerObject.name = "DecoyPlayerObject"
    }

    void Start()
    {
        try
        {
            playerObject = GameObject.Find("First Person Controller");
            playerPosition = playerObject.transform.position;
            GeneratePlayerGameObject();
        }
        catch (Exception e)
        {
            Debug.Log($"Could not reference player object: {e}");
            Debug.Log("CMSOnline could not be initialized.");
        }
    }

    void Update()
    {
        if (Vector3.Distance(playerPosition, playerObject.transform.position) > 0.01f) 
        {
            playerPosition = playerObject.transform.position;
            string formattedPosition = $"{playerPosition.x:F3},{playerPosition.y:F3},{playerPosition.z:F3}";

            // Fix format from (x1,x2,y1,y2,z1,z2) to (x1.x2,y1.y2,z1.z3)
            formattedPosition = string.Join(",",
                new string[]
                {
                    playerPosition.x.ToString("F6", System.Globalization.CultureInfo.InvariantCulture),
                    playerPosition.y.ToString("F6", System.Globalization.CultureInfo.InvariantCulture),
                    playerPosition.z.ToString("F6", System.Globalization.CultureInfo.InvariantCulture)
                });

            Debug.Log($"formatted position: {formattedPosition}");
            if (sessionType == "Server")
            {
                SendData($"0002:{formattedPosition}");
            }
            else if (sessionType == "Client")
            {
                SendData($"0002:{formattedPosition}");
            }
        }
        HostPlayerObject.transform.position = HostPlayerPosition;
    }

}