import tkinter as tk
import sys
import subprocess
import configparser

config = configparser.ConfigParser()
config.read("config.ini")

def initialize(sessionType):
    if sessionType == "Server":
        hostName = hostPlrName.get("1.0", "end-1c").strip()
        selectedProfile = mode.get()
        config.set('Internal', 'hostDecoyName', hostName)
    else:
        clientName = hostPlrName.get("1.0", "end-1c").strip()
        selectedProfile = mode.get()
        config.set('Internal', 'clientDecoyName', clientName)
    
    config.set('Internal', 'sharedProfile', selectedProfile)

    with open("config.ini", 'w') as configfile:
        config.write(configfile)

def start_server():
    initialize("Server")
    root.destroy()
    import pyserver
    sys.exit()

def start_client():
    initialize("Client")
    root.destroy()
    import pyclient
    sys.exit()

root = tk.Tk()
root.title("CMSOnline")
root.geometry("345x135")

server_btn = tk.Button(root, text="Start Server", command=start_server)
server_btn.grid(row=2, column=0, columnspan=2, pady=5)

client_btn = tk.Button(root, text="Start Client", command=start_client)
client_btn.grid(row=3, column=0, columnspan=2, pady=5)

tk.Label(root, text="Username:").grid(row=0, column=0, padx=5, pady=5, sticky="w")
hostPlrName = tk.Text(root, height=1, width=30)
hostPlrName.grid(row=0, column=1, padx=5, pady=5)

tk.Label(root, text="Select Profile").grid(row=4, column=0, padx=5, pady=0, sticky="w")

mode = tk.StringVar(value="profile0.cms21b")

radio1 = tk.Radiobutton(root, text="0", variable=mode, value="profile0.cms21b")
radio1.place(x=85, y=102)  

radio2 = tk.Radiobutton(root, text="1", variable=mode, value="profile1.cms21b")
radio2.place(x=135, y=102)  

radio3= tk.Radiobutton(root, text="2", variable=mode, value="profile2.cms21b")
radio3.place(x=185, y=102)  

radio4 = tk.Radiobutton(root, text="3", variable=mode, value="profile3.cms21b")
radio4.place(x=235, y=102)  

root.mainloop()