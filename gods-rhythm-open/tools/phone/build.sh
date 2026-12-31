# build.sh <outdir> <folder with the Vulkan headers>: makes the phone layer; then run godot with
#   VK_LAYER_PATH=<outdir> VK_INSTANCE_LAYERS=VK_LAYER_phone_limits [PHONE_VARYINGS=24] godot ...
set -e; D=$1; H=$(dirname "$0"); mkdir -p "$D"; gcc -O1 -shared -fPIC ${2:+-I$2} "$H/phone.c" -o "$D/libphone.so"
printf '{"file_format_version":"1.1.0","layer":{"name":"VK_LAYER_phone_limits","type":"GLOBAL","library_path":"./libphone.so","api_version":"1.3.0","implementation_version":"1","description":"reports the limits of a phone","functions":{"vkGetInstanceProcAddr":"phone_gipa","vkGetDeviceProcAddr":"phone_gdpa"}}}' > "$D/phone.json"
