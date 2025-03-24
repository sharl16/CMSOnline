# Initialization

import time
import threading
import os

import socket
import configparser

import logging

from colorama import init as colorama_init
from colorama import Fore
from colorama import Style

import UDPComms as U
import subprocess
import sys

import glob

colorama_init()

logging.basicConfig(
    level=logging.INFO,
    format='%(asctime)s - %(name)s - %(levelname)s - %(message)s',
    handlers=[
        logging.StreamHandler(),
        logging.FileHandler('client.log')
    ]
)

logger = logging.getLogger(__name__)
logger.setLevel(logging.INFO)

logger.debug(f"Logger active with level: {logging.getLevelName(logger.level)}")

config = configparser.ConfigParser()
config.read('config.ini')

verbose = config.getboolean("Logging", "verbose")

if verbose:
    logger.setLevel(logging.DEBUG)
    for handler in logger.handlers:
        handler.setLevel(logging.DEBUG)
    logger.debug(f"{Fore.CYAN}Verbose [DEBUG] logging enabled. Detailed messages will now be shown.{Style.RESET_ALL}")

# Python/Unity Communication:

isRunning = False

sock = U.UDPComms(udpIP="127.0.0.1", portTX=8000, portRX=8001, enableRX=True, suppressWarnings=False)

def ReceiveDataContinuous():
    while True:
        received_data = sock.ReadReceivedData()
        if received_data:
            print(f"Received from UDP: {received_data}")
            handle_udp_data(received_data)
        time.sleep(0.01)

def SignalClient():
    print("Signaling Client session to Unity.")
    sock.SendData('0001')

isRunning = True

thread = threading.Thread(target=ReceiveDataContinuous)
thread.start()

# ==========================================================

# Networking:

# Initialization: Server IP, Port, Client Socket

peer_ip = config['Client'].get('peer_address')
peer_port = int(config['Client'].get('peer_port'))

if verbose:
    logger.info(f"Server address: {Fore.CYAN}{peer_ip}{Style.RESET_ALL}")
    logger.info(f"Server port: {Fore.CYAN}{peer_port}{Style.RESET_ALL}")

if not peer_ip or not peer_port:
    input(f"{Fore.RED}Invalid peer IP or Port. Verify config.INI{Style.RESET_ALL}")
    exit()

isConnected = False

client_socket = socket.socket(socket.AF_INET, socket.SOCK_STREAM)

print(f"{Fore.LIGHTBLUE_EX}Acting as Client!{Style.RESET_ALL}")

# Event Loop

def ConnectToServer():
    print(f"Attempting to connect on: {Fore.CYAN}{peer_ip}:{peer_port}{Style.RESET_ALL}..")
    try:
        client_socket.connect((peer_ip, peer_port))
        isConnected = True
    except Exception as e:
        print(f"{Fore.YELLOW}Failed to connect to {peer_ip}:{peer_port} / Reason: {e}{Style.RESET_ALL}")
        prompt = input("Press (y) to retry connection.")
        if str.lower(prompt) == "y":
            ConnectToServer()
        else:
            quit()

def handle_udp_data(data):
    opcode = data[:4]
    logger.debug(f"Decoded opcode: {opcode}")
    if opcode == "0006":
        #CMSOnline.dll is ready to receive input.
        SignalClient()
    if opcode == "0002":
        # Host position moved
        position = data[5:]
        logger.info(f"Set Host Position: {position}")
        sock.SendData(f"0004:{position}")
    elif opcode == "0003":
        # Client position moved
        position = data[5:]
        logger.info(f"Set Client Position: {position}")
        nPosition = f"0005:{position}"
        client_socket.sendall(nPosition.encode('utf-8'))
        print(f"Sent: {nPosition}")
        # Received shared save binary as string
    if opcode == "0008":
        config.set('Internal', 'hostdecoyname', data[5:])

def get_linux_game_path():
    steam_path = os.path.expanduser("~/.steam/steam")
    compatdata_path = os.path.join(steam_path, "steamapps", "compatdata")
    gamefolder = glob.glob(os.path.join(compatdata_path, "*/pfx/drive_c/users/steamuser/AppData/LocalLow/Red Dot Games/Car Mechanic Simulator 2021/Save"))
    if gamefolder:
        return gamefolder[0]  
    else:
        return None  

def write_shared_save(data):
    name = config['Internal'].get('sharedprofile')
    if sys.platform.startswith("linux"):
        logger.info(f"{Fore.LIGHTYELLOW_EX}Detected Linux platform{Style.RESET_ALL}")
        save_path = get_linux_game_path()
        if not save_path:
            logger.warning(f"{Fore.YELLOW}CMS21 Folder not found.{Style.RESET_ALL}")
        client_save_path = os.path.join(save_path, name)
    else:
        logger.info(f"{Fore.LIGHTYELLOW_EX}Detected Win32 platform{Style.RESET_ALL}")
        app_data_path = os.getenv('APPDATA')
        save_path = os.path.join(app_data_path.replace('Roaming', 'LocalLow'), r'Red Dot Games', r'Car Mechanic Simulator 2021', r'Save')
        client_save_path = os.path.join(save_path, name)

    logger.debug(f"Writing shared save to: {name}")
    try:
        with open(client_save_path, 'wb') as file:
            file.write(data)
    except Exception as e:
        logger.error(f"{Fore.RED}Could not write shared save: {e}{Style.RESET_ALL}")

    logger.info("Successfully written save data.")

    try:
        game_path = r'C:\Games\Car Mechanic Simulator 2021\Car Mechanic Simulator 2021.exe'
        # subprocess.Popen([game_path])
    except Exception:
        logger.error(f"{Fore.YELLOW}Could not launch CMS21 automatically.{Style.RESET_ALL}")

    logger.info(f"{Fore.CYAN}It is now safe to launch the game.{Style.RESET_ALL}")


def handle_server():
    while True:
        try:
            data = client_socket.recv(512000)
            if not data:
                print(f"{Fore.YELLOW}Server disconnected!{Style.RESET_ALL}")
                break

            if data.startswith(b"TEXT"):
                decodedData = data[5:].decode('utf-8')
                print(f"Received from remote (text): {Fore.MAGENTA}{decodedData}{Style.RESET_ALL}")
                sock.SendData(decodedData)  
            elif data.startswith(b"BINARY"):
                binary_data = data[13:]
                print(f"Received binary data: {Fore.LIGHTCYAN_EX}{binary_data[:20]}...{Style.RESET_ALL}")  
                write_shared_save(binary_data)     
            else:
                print(f"{Fore.YELLOW}Unknown data format received!{Style.RESET_ALL}")
        except Exception as e:
            print(f"{Fore.RED}{e}{Style.RESET_ALL}")
            break


ConnectToServer()

server_thread = threading.Thread(target=handle_server)
server_thread.daemon = True  
server_thread.start()

# if not isConnected:
#     quit()

while True:
    message = input(f"Connected to: {Fore.CYAN}{peer_ip}:{peer_port}{Style.RESET_ALL}  ")
    # if message.lower() == 'exit':
    #     break
    client_socket.sendall(message.encode('utf-8'))
    print(f"Sent: {Fore.MAGENTA}{message}{Style.RESET_ALL}")
    time.sleep(0.01)