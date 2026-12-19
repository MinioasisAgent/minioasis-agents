#!/bin/sh
# Makes the certificates of the UAT proxy in ./certs (see README.md, "Setup").
#
#   sh make-certs.sh <old bot image>
#
# 1. A certificate authority (CA) of the proxy's own, valid for 60 days.
# 2. A server certificate for api.telegram.org, signed by that CA. The CA's private key is deleted afterwards, so
#    nothing on the server can sign another certificate.
# 3. The trust file for the old bot: the default trust file (cacerts) of the old bot's own Java, plus the proxy's CA,
#    so that the old bot still trusts every public CA. keytool runs inside the old bot's image.
set -eu

image="${1:?usage: sh make-certs.sh <old bot image, as docker image ls shows it>}"
cd "$(dirname "$0")"
mkdir -p certs
cd certs
if [ -e server.crt ]; then
    echo "certs/server.crt exists already; delete the folder certs to make new certificates." >&2
    exit 1
fi

openssl req -x509 -newkey rsa:2048 -nodes -days 60 -subj "/CN=UAT Telegram proxy CA" \
    -addext "basicConstraints=critical,CA:TRUE" -addext "keyUsage=critical,keyCertSign,cRLSign" \
    -keyout ca.key -out ca.crt
openssl req -newkey rsa:2048 -nodes -subj "/CN=api.telegram.org" -keyout server.key -out server.csr
printf 'subjectAltName=DNS:api.telegram.org\nbasicConstraints=CA:FALSE\nkeyUsage=digitalSignature,keyEncipherment\nextendedKeyUsage=serverAuth\n' > server.ext
openssl x509 -req -days 60 -in server.csr -CA ca.crt -CAkey ca.key -CAcreateserial -extfile server.ext -out server.crt
rm -f ca.key ca.srl server.csr server.ext
chmod 600 server.key

# keytool and cacerts are found from the keytool on the image's PATH, or else from JAVA_HOME. Both Java 8 (jre/lib)
# and later versions (lib) are covered. The password "changeit" is the JDK's default for cacerts; the trust file holds
# only public certificates, so the password is no secret.
docker run --rm --user "$(id -u):$(id -g)" --entrypoint sh -v "$PWD:/certs" "$image" -c '
    set -eu
    keytool="$(command -v keytool || echo "$JAVA_HOME/bin/keytool")"
    java_home="$(dirname "$(dirname "$(readlink -f "$keytool")")")"
    cacerts="$java_home/lib/security/cacerts"
    [ -f "$cacerts" ] || cacerts="$java_home/jre/lib/security/cacerts"
    cp "$cacerts" /certs/truststore
    chmod 644 /certs/truststore
    "$keytool" -importcert -noprompt -alias uat-telegram-proxy -file /certs/ca.crt -keystore /certs/truststore -storepass changeit
'
echo "Made certs/server.crt, certs/server.key, and certs/truststore."
