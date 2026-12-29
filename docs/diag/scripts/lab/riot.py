# Stand-in for the match server: sends every packet back, with the address it came from.
import socket
s=socket.socket(socket.AF_INET,socket.SOCK_DGRAM); s.bind(("0.0.0.0",7024))
while True:
    d,a=s.recvfrom(2048); s.sendto(d+b"|"+a[0].encode(),a)
