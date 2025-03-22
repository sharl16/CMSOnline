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
                GeneratePlayerGameObject();
                isInitialized = true;
                SendData("0006"); 
            }
        }

        public override void OnLateUpdate()
        {
            if (isInitialized)
            {
                UpdatePlayerPosition();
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

            if (decodedOpCode == "0004")   // OP 0004: Set new host's DecoyPlayerObject on client-side position.
            {
                if (sessionType == "Server")
                {
                    MelonLogger.Msg($"OP: {decodedOpCode} is executable on client-side only!");
                    return;
                }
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
                if (Vector3.Distance(newPosition, DecoyPlayerObject.transform.localPosition) > 0.01f)
                {
                    dpRigidBody.MovePosition(newPosition);
                    return;
                }
                MelonLogger.Msg("No significant movement, ignoring position change.");
                return;
            }

            if (decodedOpCode == "0005")// OP 0005: Set new host's DecoyPlayerObject on server-side position.
            {
                if (sessionType == "Client")
                {
                    MelonLogger.Msg($"OP: {decodedOpCode} is executable on server-side only!");
                    return;
                }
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
                if (Vector3.Distance(newPosition, DecoyPlayerObject.transform.localPosition) > 0.01f) 
                {
                    dpRigidBody.MovePosition(newPosition);
                    return;
                }
                MelonLogger.Msg("No significant movement, ignoring position change.");
                return;
            }

            if (input == "0000") // Server
            {
                if (sessionType != "Not Set")
                {
                    MelonLogger.Msg($"sessionType is already set to {sessionType}. Cannot set Session to {input}.");
                    SendData($"Failed to set sessionType: sessionType is already set to {sessionType}. Cannot set Session to {input}.");
                    return;
                }
                sessionType = "Server";
                MelonLogger.Msg($"Set sessionType to {sessionType}, session acting as Server");
                DecoyPlayerObject.name = "DecoyClientPlayerObject";
                SendData("Sucessfully set sessionType to Server");
                return;
            }

            if (input == "0001") // Client
            {
                if (sessionType != "Not Set")
                {
                    MelonLogger.Msg($"sessionType is already set to {sessionType}. Cannot set Session to {input}.");
                    SendData($"Failed to set sessionType: sessionType is already set to {sessionType}. Cannot set Session to {input}.");
                    return;
                }
                sessionType = "Client";
                MelonLogger.Msg($"Set sessionType to {sessionType}, session acting as Client");
                DecoyPlayerObject.name = "DecoyHostPlayerObject";
                SendData("Sucessfully set sessionType to Client");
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

        GameObject DecoyPlayerObject;
        Rigidbody dpRigidBody;

        public string sessionType = "Not Set";


        void GeneratePlayerGameObject()
        {
            DecoyPlayerObject = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            // RigidBody
            dpRigidBody = DecoyPlayerObject.AddComponent<Rigidbody>();
            dpRigidBody.isKinematic = true;

            // Use HDRP Shader (Otherwise object will be invisible!)
            Material hdrpMaterial = new Material(Shader.Find("HDRP/Lit"));
            hdrpMaterial.color = Color.yellow;


            Renderer renderer = DecoyPlayerObject.GetComponent<Renderer>();
            if (renderer != null)
            {
                renderer.material = hdrpMaterial;
            }
            Collider collider = DecoyPlayerObject.GetComponent<Collider>();
            if (collider != null)
            {
                collider.enabled = false;
            }
        }

        void LocatePlayerObject()
        {
            try
            {
                try
                {
                    playerPosition = Camera.main.transform.position;
                }
                catch (Exception e)
                {
                    MelonLogger.Error(e);
                }
            }
            catch (Exception e)
            {
                Debug.Log($"Could not reference player object: {e}");
                Debug.Log("CMSOnline could not be initialized.");
            }
        }

        void UpdatePlayerPosition()
        {
            if (Vector3.Distance(playerPosition, Camera.main.transform.position) > 0.01f)
            {
                playerPosition = Camera.main.transform.position;
                if (sessionType == "Server")
                {
                    MelonLogger.Msg($"New Host Position (Vector3): {playerPosition.ToString()}");
                    SendData($"0002:{playerPosition.ToString()}");
                }
                if (sessionType == "Client")
                {
                    MelonLogger.Msg($"New Client Position (Vector3): {playerPosition.ToString()}");
                    SendData($"0003:{playerPosition.ToString()}");
                }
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
