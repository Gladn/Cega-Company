#!/bin/sh
set -eu

chain=CEGA-DIRECT-HTTPS
ip=$(cat /opt/cega-direct-https/ip-address)
case $ip in ''|*[!0-9.]*) exit 1 ;; esac

redirect() {
    iptables -w 5 -t nat "$@" PREROUTING -i eth0 -d "$ip/32" -p tcp --dport 443 -j "$chain"
}

case ${1:-} in
    on)
        if redirect -C 2>/dev/null; then exit 0; fi
        prefixes=$(iptables -w 5 -S CEGA-443 |
            awk '$1 == "-A" && $2 == "CEGA-443" && NF == 6 && $3 == "-s" && $5 == "-j" && $6 == "RETURN" {print $4}')
        [ -n "$prefixes" ]
        iptables -w 5 -t nat -N "$chain"
        trap 'iptables -w 5 -t nat -F "$chain"; iptables -w 5 -t nat -X "$chain"' EXIT
        for prefix in $prefixes; do
            iptables -w 5 -t nat -A "$chain" -s "$prefix" -j RETURN
        done
        iptables -w 5 -t nat -A "$chain" -p tcp -j REDIRECT --to-ports 8443
        redirect -I
        trap - EXIT
        ;;
    off)
        if redirect -C 2>/dev/null; then redirect -D; fi
        if iptables -w 5 -t nat -S "$chain" >/dev/null 2>&1; then
            iptables -w 5 -t nat -F "$chain"
            iptables -w 5 -t nat -X "$chain"
        fi
        ;;
    *)
        exit 2
        ;;
esac
