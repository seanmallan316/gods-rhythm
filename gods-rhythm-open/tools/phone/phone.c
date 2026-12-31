// A thin layer between Godot and the graphics driver of the test machine: it reports the limits of a phone.
// So a shader that a phone would refuse is refused here as well. Built and used by tools/phone/build.sh and run.sh
#include <vulkan/vulkan.h>
#include <vulkan/vk_layer.h>
#include <string.h>
#include <stdlib.h>
static PFN_vkGetInstanceProcAddr next_gipa; static PFN_vkGetDeviceProcAddr next_gdpa; static VkInstance inst;
static void cut(VkPhysicalDeviceLimits *l) {
	const char *e = getenv("PHONE_VARYINGS"); uint32_t v = (e ? atoi(e) : 24) * 4;
	if (l->maxVertexOutputComponents > v) l->maxVertexOutputComponents = v;
	if (l->maxFragmentInputComponents > v) l->maxFragmentInputComponents = v;
	if (l->maxPerStageDescriptorSamplers > 128) l->maxPerStageDescriptorSamplers = 128;
	if (l->maxVertexInputAttributes > 16) l->maxVertexInputAttributes = 16;
	if (l->maxUniformBufferRange > 65536) l->maxUniformBufferRange = 65536;
	if (l->maxImageDimension2D > 8192) l->maxImageDimension2D = 8192;
}
static VKAPI_ATTR void VKAPI_CALL props(VkPhysicalDevice d, VkPhysicalDeviceProperties *p) { ((PFN_vkGetPhysicalDeviceProperties)next_gipa(inst, "vkGetPhysicalDeviceProperties"))(d, p); cut(&p->limits); }
static VKAPI_ATTR void VKAPI_CALL props2(VkPhysicalDevice d, VkPhysicalDeviceProperties2 *p) { PFN_vkGetPhysicalDeviceProperties2 f = (PFN_vkGetPhysicalDeviceProperties2)next_gipa(inst, "vkGetPhysicalDeviceProperties2"); if (!f) f = (PFN_vkGetPhysicalDeviceProperties2)next_gipa(inst, "vkGetPhysicalDeviceProperties2KHR"); f(d, p); cut(&p->properties.limits); }
static VKAPI_ATTR VkResult VKAPI_CALL mk_inst(const VkInstanceCreateInfo *ci, const VkAllocationCallbacks *a, VkInstance *out) {
	VkLayerInstanceCreateInfo *c = (VkLayerInstanceCreateInfo *)ci->pNext; while (c && !(c->sType == VK_STRUCTURE_TYPE_LOADER_INSTANCE_CREATE_INFO && c->function == VK_LAYER_LINK_INFO)) c = (VkLayerInstanceCreateInfo *)c->pNext;
	if (!c) return VK_ERROR_INITIALIZATION_FAILED;
	next_gipa = c->u.pLayerInfo->pfnNextGetInstanceProcAddr; c->u.pLayerInfo = c->u.pLayerInfo->pNext; VkResult r = ((PFN_vkCreateInstance)next_gipa(NULL, "vkCreateInstance"))(ci, a, out); if (r == VK_SUCCESS) inst = *out; return r;
}
static VKAPI_ATTR VkResult VKAPI_CALL mk_dev(VkPhysicalDevice d, const VkDeviceCreateInfo *ci, const VkAllocationCallbacks *a, VkDevice *out) {
	VkLayerDeviceCreateInfo *c = (VkLayerDeviceCreateInfo *)ci->pNext; while (c && !(c->sType == VK_STRUCTURE_TYPE_LOADER_DEVICE_CREATE_INFO && c->function == VK_LAYER_LINK_INFO)) c = (VkLayerDeviceCreateInfo *)c->pNext;
	if (!c) return VK_ERROR_INITIALIZATION_FAILED;
	PFN_vkGetInstanceProcAddr g = c->u.pLayerInfo->pfnNextGetInstanceProcAddr; next_gdpa = c->u.pLayerInfo->pfnNextGetDeviceProcAddr; c->u.pLayerInfo = c->u.pLayerInfo->pNext; return ((PFN_vkCreateDevice)g(inst, "vkCreateDevice"))(d, ci, a, out);
}
VKAPI_ATTR PFN_vkVoidFunction VKAPI_CALL phone_gdpa(VkDevice d, const char *n) { if (!strcmp(n, "vkGetDeviceProcAddr")) return (PFN_vkVoidFunction)phone_gdpa; return next_gdpa ? next_gdpa(d, n) : NULL; }
VKAPI_ATTR PFN_vkVoidFunction VKAPI_CALL phone_gipa(VkInstance i, const char *n) {
	if (!strcmp(n, "vkGetInstanceProcAddr")) return (PFN_vkVoidFunction)phone_gipa;
	if (!strcmp(n, "vkCreateInstance")) return (PFN_vkVoidFunction)mk_inst;
	if (!strcmp(n, "vkCreateDevice")) return (PFN_vkVoidFunction)mk_dev;
	if (!strcmp(n, "vkGetDeviceProcAddr")) return (PFN_vkVoidFunction)phone_gdpa;
	if (!strcmp(n, "vkGetPhysicalDeviceProperties")) return (PFN_vkVoidFunction)props;
	if (!strcmp(n, "vkGetPhysicalDeviceProperties2") || !strcmp(n, "vkGetPhysicalDeviceProperties2KHR")) return (PFN_vkVoidFunction)props2;
	return next_gipa ? next_gipa(i, n) : NULL;
}
