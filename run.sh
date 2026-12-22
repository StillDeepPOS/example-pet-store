#!/bin/sh
# StillDeep Pet Store on Linux or macOS: builds the desktop register and starts it against the hosted demo
# (demo/demo-identity.enc). Needs only the .NET SDK of global.json; Linux needs OpenSSL 3.5 or later (ML-KEM, ML-DSA).
set -e
cd "$(dirname "$0")"
exec dotnet run --project PetStore/Store -c Debug
