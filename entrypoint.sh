#!/bin/sh
set -eu

# Oracle wallet files are mounted as runtime secrets by the deployment platform.
# Local/container development can use a non-wallet Oracle connection string.
SECRET_DIR="${ORACLE_WALLET_SECRET_DIR:-/etc/secrets}"
WALLET_DIR="${ORACLE_WALLET_DIR:-/tmp/oracle-wallet}"
WALLET_REQUIRED="${ORACLE_WALLET_REQUIRED:-false}"

if [ -f "$SECRET_DIR/tnsnames.ora" ] &&
   [ -f "$SECRET_DIR/sqlnet.ora" ] &&
   [ -f "$SECRET_DIR/cwallet.sso.b64" ]; then
    mkdir -p "$WALLET_DIR"
    cp "$SECRET_DIR/tnsnames.ora" "$WALLET_DIR/tnsnames.ora"
    cp "$SECRET_DIR/sqlnet.ora" "$WALLET_DIR/sqlnet.ora"
    base64 -d "$SECRET_DIR/cwallet.sso.b64" > "$WALLET_DIR/cwallet.sso"
    chmod 600 "$WALLET_DIR/cwallet.sso"
    export TNS_ADMIN="$WALLET_DIR"
elif [ "$WALLET_REQUIRED" = "true" ]; then
    echo "Oracle wallet secrets are required but one or more wallet files are missing." >&2
    exit 1
else
    echo "Oracle wallet secrets not mounted; using the configured Oracle connection string."
fi

exec dotnet EventManagementSystem.dll
