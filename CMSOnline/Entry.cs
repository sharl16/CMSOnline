using UnityEngine;
using System.Collections;
using System;
using System.Text;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using JetBrains.Annotations;
using System.Linq;
using MelonLoader;

namespace CMSOnline
{
    public class Entry : MelonMod
    {
        // MelonLoader

        bool isInitialized = false;
        public override void OnSceneWasLoaded(int buildIndex, string sceneName)
        {
            if (sceneName == "garage")
            {
                MelonLogger.Msg("Reached 'garage', Enabling UDP");
                InitializeUDP();
                LocatePlayerObject();
                isInitialized = true;
            }
        }

        public override void OnLateUpdate()
        {
            if (isInitialized)
            {
                UpdateHostPlayerPosition();
            } 
        }

        public override void OnApplicationQuit()
        {
            OnDisable();
        }

        // UDPSocket

        public bool isTxStarted = false;

        string IP = "127.0.0.1"; // local host
        int rxPort = 8000; // port to receive data from Python on
        int txPort = 8001; // port to send data to Python on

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
                MelonLogger.Msg(err.ToString());
            }
        }

        void InitializeUDP() // Originally "Awake()"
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
            MelonLogger.Msg("UDP Comms Initialised");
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
                    MelonLogger.Msg(text);
                    ProcessInput(text);
                }
                catch (Exception err)
                {
                    MelonLogger.Msg(err.ToString());
                }
            }
        }

        float ConvertStringToFloat(string str)
        {
            if (float.TryParse(str, out float result))
            {
                return result;
            }
            else
            {
                MelonLogger.Msg("Failed to convert string to float.");
                return 0f;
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
                MelonLogger.Msg($"Raw Position: {input}");
                string formattedPosition = input.Substring(5);
                MelonLogger.Msg($"formattedPosition (Step 1/2): {formattedPosition}");
                string posX = formattedPosition.Substring(1, formattedPosition.IndexOf(',') - 1);
                string posY = formattedPosition.Substring(formattedPosition.IndexOf(',') + 2, formattedPosition.IndexOf(',', formattedPosition.IndexOf(',') + 1) - formattedPosition.IndexOf(',') - 2);
                string posZ = formattedPosition.Substring(formattedPosition.LastIndexOf(',') + 2, formattedPosition.Length - formattedPosition.LastIndexOf(',') - 3);
                MelonLogger.Msg($"Extracted PosX: {posX} , PosY: {posY} , PosZ: {posZ}");
                float convertedPosX = ConvertStringToFloat(posX);
                float convertedPosY = ConvertStringToFloat(posY);
                float convertedPosZ = ConvertStringToFloat(posZ);
                Vector3 newPosition = new Vector3(convertedPosX, convertedPosY, convertedPosZ);
                if (newPosition != playerObject.transform.position)
                {
                    HostPlayerObject.transform.position = newPosition;
                }                
                return;
            }

            if (input == "Set session as server.") // Server
            {
                if (sessionType != "Not Set")
                {
                    MelonLogger.Msg($"sessionType is already set to {sessionType}. Cannot set Session to {input}.");
                    SendData($"Failed to set sessionType: sessionType is already set to {sessionType}. Cannot set Session to {input}.");
                    return;
                }
                sessionType = "Server";
                MelonLogger.Msg($"Set sessionType to {sessionType}, session acting as Server");
                SendData("Sucessfully set sessionType to Server");
                return;
            }

            MelonLogger.Msg($"Data: '{input}' could not be processed: Unknown Input.");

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
            if (playerObject == null)
            {
                MelonLogger.Error("No Player Object!");
            }
            HostPlayerObject = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            HostPlayerObject.transform.position = playerObject.transform.position;
            HostPlayerObject.transform.rotation = playerObject.transform.rotation;
            HostPlayerObject.GetComponent<Collider>().enabled = false; // Disable GameObject collision to prevent weird behavior.
            HostPlayerObject.name = "DecoyHostPlayerObject";
        }

        void LocatePlayerObject()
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

        void UpdateHostPlayerPosition()
        {
            if (Vector3.Distance(HostPlayerPosition, playerObject.transform.position) > 0.01f)
            {
                HostPlayerPosition = playerObject.transform.position;
                MelonLogger.Msg($"New Host Position (Vector3): {HostPlayerPosition.ToString()}");
                SendData($"0002:{HostPlayerPosition.ToString()}");
            }

            //if (Vector3.Distance(playerPosition, playerObject.transform.position) > 0.01f)
            //{
            //    playerPosition = playerObject.transform.position;
            //    string formattedPosition = $"{playerPosition.x:F4},{playerPosition.y:F2},{playerPosition.z:F4}";

            //    // Fix format from (x1,x2,y1,y2,z1,z2) to (x1.x2,y1.y2,z1.z3)
            //    formattedPosition = string.Join(",",
            //        new string[]
            //        {
            //        playerPosition.x.ToString("F6", System.Globalization.CultureInfo.InvariantCulture),
            //        playerPosition.y.ToString("F6", System.Globalization.CultureInfo.InvariantCulture),
            //        playerPosition.z.ToString("F6", System.Globalization.CultureInfo.InvariantCulture)
            //        });

            //    MelonLogger.Msg($"");
            //    MelonLogger.Msg($"formatted position: {formattedPosition}");
            //    if (sessionType == "Server")
            //    {
            //        SendData($"0002:{formattedPosition}");
            //    }
            //    else if (sessionType == "Client")
            //    {
            //        SendData($"0002:{formattedPosition}");
            //    }
            //}
            ////HostPlayerObject.transform.position = HostPlayerPosition;
        }
    }
}
