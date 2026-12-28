#!/bin/sh
# StillDeep Pet Store on Linux or macOS: builds the desktop register and starts it against the hosted demo
# (demo/demo-identity.enc). Needs only the .NET SDK of global.json; Linux needs OpenSSL 3.5 or later (ML-KEM, ML-DSA).
#
#   ./run.sh [--lang en]
set -e
cd "$(dirname "$0")"
if ! dotnet --version >/dev/null 2>&1; then
    cat >&2 <<'MISSING'
The .NET SDK of global.json is not installed. On Ubuntu 26.04:

    sudo add-apt-repository -y ppa:dotnet/backports
    sudo apt update && sudo apt install -y dotnet-sdk-11.0

Elsewhere: https://dotnet.microsoft.com/download/dotnet/11.0
MISSING
    exit 127
fi
echo "Building the register (the first build downloads its packages and takes a few minutes)..."
dotnet build PetStore/Store -c Debug --nologo -v q -tl:off -clp:ErrorsOnly
exec dotnet run --no-build --project PetStore/Store -c Debug -- "$@"
