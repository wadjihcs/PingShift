# Turns one player's relay on, in a container with --cap-add NET_ADMIN --sysctl net.ipv4.conf.all.arp_ignore=1 (or it tells the
# others in the test network that it is Riot): pc.sh SERVER. /pathrelay is the server's own build, and
# /pc.key this PC's key in hex. The address goes on the loopback card, as PingShift's service does on Windows.
nohup /pathrelay client --lines $1:51900 /pc.key 162.249.72.5 > /relay.log 2>&1 &
ip addr add 162.249.72.5/32 dev lo; sleep 2; tail -n1 /relay.log
