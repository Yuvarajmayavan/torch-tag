# Puts Photon's kit and the app's number into the project, if this build may know them: bash tools/photon/open.sh (needs PHOTON_APP_ID)
[ ${#PHOTON_APP_ID} = 36 ] || { echo "no online part: the secret PHOTON_APP_ID has ${#PHOTON_APP_ID} letters instead of 36"; exit 0; }
[ -f tools/photon/kit.enc ] || { echo "no online part: no kit"; exit 0; }
openssl enc -d -aes-256-cbc -pbkdf2 -iter 200000 -pass env:PHOTON_APP_ID -in tools/photon/kit.enc -out /tmp/kit.tgz && tar xzf /tmp/kit.tgz -C unity/Assets && rm -f /tmp/kit.tgz || { echo "the kit does not open with this number"; exit 1; }
printf 'namespace TorchTag { public static class SdCloudKey { public const string Id = "%s"; } }\n' "$PHOTON_APP_ID" > unity/Assets/Scripts/Runtime/SdCloudKey.cs
echo "-define:WARDOOR_PHOTON" > unity/Assets/csc.rsp; echo "online part: ready"
