FROM ubuntu:24.04
RUN apt-get update && DEBIAN_FRONTEND=noninteractive apt-get install -y systemd systemd-sysv dbus iproute2 iputils-ping python3 iptables wireguard-tools procps sudo ca-certificates && systemctl mask systemd-logind getty.target console-getty.service systemd-udevd.service systemd-networkd-wait-online.service
STOPSIGNAL SIGRTMIN+3
CMD ["/sbin/init"]
