/*
A MelonMod that adds multiplayer functionalty to Car Mechanic Simulator 2021
It works by communicating to a python script via UDP, which python script is then
responsible for processing and transfering that data to the client.

Python server communicates with the client using a local network and a Tailnet to avoid the hassle
of setting up a safe NAT and proper Firewalls 
(https://tailscale.com/)

Two-way communication between Python 3 and Unity (C#) - Y. T. Elashry
(https://github.com/Siliconifier/Python-Unity-Socket-Communication)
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
using MelonLoader;
using static System.Net.Mime.MediaTypeNames;
using Unity.Baselib;
using HarmonyLib;
using System.Reflection;

namespace CMSOnline
{
    public class Entry : MelonMod
    {
        public static Entry Instance { get; private set; } = new Entry();
        private Entry() { }
        // MelonLoader

        bool isInitialized = false;
        public override void OnSceneWasLoaded(int buildIndex, string sceneName)
        {
            if (sceneName == "garage")
            {
                MelonLogger.Msg("Reached 'garage', Enabling UDP");
                UDPSocket.Instance.InitializeUDP();
                PlayerGameObjectHandler.Instance.LocatePlayerObject();
                PlayerGameObjectHandler.Instance.GeneratePlayerGameObject();
                isInitialized = true;
                UDPSocket.Instance.SendData("0006");
            }
        }

        public override void OnLateUpdate()
        {
            if (isInitialized)
            {
                PlayerGameObjectHandler.Instance.UpdatePlayerPosition();
            }
        }

        public override void OnApplicationQuit()
        {
            UDPSocket.Instance.OnDisable();
        }
     }

    public class UDPSocket
    {
        public static UDPSocket Instance { get; private set; } = new UDPSocket();
        private UDPSocket() { }
        // UDPSocket

        public bool isTxStarted = false;

        string IP = "127.0.0.1"; // local host
        int rxPort = 8000; // port to receive data from Python on
        int txPort = 8001; // port to send data to Python on

        // Create necessary UdpClient objects
        UdpClient client;
        IPEndPoint remoteEndPoint;
        Thread receiveThread; // Receiving Thread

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

        public void InitializeUDP() // Originally "Awake()"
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
        void ReceiveData()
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

        //Prevent crashes - close clients and threads properly!
        public void OnDisable()
        {
            if (receiveThread != null)
                receiveThread.Abort();

            client.Close();
        }

        public void ProcessInput(string input)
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
                if (Misc.Instance.sessionType == "Server")
                {
                    MelonLogger.Msg($"OP: {decodedOpCode} is executable on client-side only!");
                    return;
                }
                PlayerGameObjectHandler.Instance.HandlePositionChange(input);
                return;
            }

            if (decodedOpCode == "0005")// OP 0005: Set new host's DecoyPlayerObject on server-side position.
            {
                if (Misc.Instance.sessionType == "Client")
                {
                    MelonLogger.Msg($"OP: {decodedOpCode} is executable on server-side only!");
                    return;
                }
                PlayerGameObjectHandler.Instance.HandlePositionChange(input);
                return;
            }

            if (input == "0000") // Server
            {
                Misc.Instance.HandleSessionTypeChange(input);
                return;
            }

            if (input == "0001") // Client
            {
                Misc.Instance.HandleSessionTypeChange(input);
                return;
            }

            MelonLogger.Msg($"Data: '{input}' could not be processed: Unknown Input.");

            // ==========================================
        }
        }

    public class PlayerGameObjectHandler
    {
        public static PlayerGameObjectHandler Instance { get; private set; } = new PlayerGameObjectHandler();
        private PlayerGameObjectHandler() { }
        // CMS Online
        Vector3 playerPosition;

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

        GameObject DecoyPlayerObject;
        Rigidbody dpRigidBody;

        public void HandlePositionChange(string input)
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
            if (Vector3.Distance(newPosition, DecoyPlayerObject.transform.localPosition) > 0.01f)
            {
                dpRigidBody.MovePosition(newPosition);
                return;
            }
            MelonLogger.Msg("No significant movement, ignoring position change.");
        }

        public void GeneratePlayerGameObject()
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
            DecoyPlayerObject.name = "DecoyPlayerObject";
        }

        public void LocatePlayerObject()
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

        public void UpdatePlayerPosition()
        {
            if (Vector3.Distance(playerPosition, Camera.main.transform.position) > 0.01f)
            {
                playerPosition = Camera.main.transform.position;
                if (Misc.Instance.sessionType == "Server")
                {
                    MelonLogger.Msg($"New Host Position (Vector3): {playerPosition.ToString()}");
                    UDPSocket.Instance.SendData($"0002:{playerPosition.ToString()}");
                }
                if (Misc.Instance.sessionType == "Client")
                {
                    MelonLogger.Msg($"New Client Position (Vector3): {playerPosition.ToString()}");
                    UDPSocket.Instance.SendData($"0003:{playerPosition.ToString()}");
                }
            }
        }
    }

    public class Misc
    {
        public static Misc Instance { get; private set; } = new Misc();
        private Misc() { }

        public string sessionType = "Not Set";

        public void HandleSessionTypeChange(string input)
        {
            if (sessionType != "Not Set")
            {
                MelonLogger.Msg($"sessionType is already set to {sessionType}. Cannot set Session to {input}.");
                UDPSocket.Instance.SendData($"Failed to set sessionType: sessionType is already set to {sessionType}. Cannot set Session to {input}.");
                return;
            }
            if (input == "0000")
            { sessionType = "Server"; }
            else
            { sessionType = "Client"; }

            MelonLogger.Msg($"Set sessionType to {sessionType}, session acting as {sessionType}");
            UDPSocket.Instance.SendData($"Sucessfully set sessionType to {sessionType}");
        }
    }

    public class HarmonyAssets
    {
        // Moving Car

        [HarmonyPatch(typeof(CarLoaderPlaces))]
        [HarmonyPatch("ChangeGroundPosition", new Type[] { typeof(CarLoader), typeof(int), typeof(CarPlace) })]
        public class PatchChangeGroundPosition // The method where it moves car n from point A to point B
        {
            public static void Postfix(ref CarLoader carLoader, ref int From, CarPlace carPlace)
            {
                MelonLogger.Msg($"Called ChangeGroundPosition with carLoader: {carLoader.carToLoad} from int: {From} to {carPlace}");
            }
        }

        // Loading Car

        [HarmonyPatch(typeof(CarLoader))]
        [HarmonyPatch("LoadCar", new Type[] { typeof(string) })]

        public class PatchLoadCar
        {
            public static void Postfix(ref string name)
            {
                MelonLogger.Msg($"LoadCar() called and patched. Loaded car: {name}");
            }
        }
    }  
}