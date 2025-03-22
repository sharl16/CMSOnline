import tkinter as tk
import sys
import json
import subprocess

def initialize():
    hostName = hostPlrName.get("1.0", "end-1c").strip()
    clientName = clientPlrName.get("1.0", "end-1c").strip()
    selectedProfile = mode.get()

    data = {
        "hostDecoyName" : hostName,
        "clientDecoyName" : clientName,
        "sharedProfile": selectedProfile
    }

    with open ("internal.json", "w") as jsonf:
        json.dump(data, jsonf, indent=4)

    game_path = r'C:\Games\Car Mechanic Simulator 2021\Car Mechanic Simulator 2021.exe'
    subprocess.Popen([game_path])

def start_server():
    initialize()
    root.destroy()
    import pyserver
    sys.exit()

def start_client():
    initialize()
    root.destroy()
    import pyclient
    sys.exit()

root = tk.Tk()
root.title("CMSOnline")
root.geometry("350x150")

# Buttons
server_btn = tk.Button(root, text="Start Server", command=start_server)
server_btn.grid(row=2, column=0, columnspan=2, pady=5)

client_btn = tk.Button(root, text="Start Client", command=start_client)
client_btn.grid(row=3, column=0, columnspan=2, pady=5)

tk.Label(root, text="Host Name:").grid(row=0, column=0, padx=5, pady=5, sticky="w")
hostPlrName = tk.Text(root, height=1, width=30)
hostPlrName.grid(row=0, column=1, padx=5, pady=5)

tk.Label(root, text="Client Name:").grid(row=1, column=0, padx=5, pady=5, sticky="w")
clientPlrName = tk.Text(root, height=1, width=30)
clientPlrName.grid(row=1, column=1, padx=5, pady=5)

tk.Label(root, text="Select").grid(row=2, column=0, padx=5, pady=0, sticky="w")
tk.Label(root, text="Profile").grid(row=3, column=0, padx=5, pady=0, sticky="w")

mode = tk.StringVar(value="profile0.cms21b")

radio1 = tk.Radiobutton(root, text="0", variable=mode, value="profile0.cms21b")
radio1.grid(row=2, column=0, padx=2, pady=2, sticky="e")

radio2 = tk.Radiobutton(root, text="1", variable=mode, value="profile1.cms21b")
radio2.grid(row=3, column=0, padx=2, pady=2, sticky="e")

radio3 = tk.Radiobutton(root, text="2", variable=mode, value="profile2.cms21b")
radio3.grid(row=2, column=1, padx=0, pady=0, sticky="w")

radio4 = tk.Radiobutton(root, text="3", variable=mode, value="profile3.cms21b")
radio4.grid(row=3, column=1, padx=0, pady=0, sticky="w")


root.mainloop()