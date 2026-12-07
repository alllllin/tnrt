using UnityEngine;
using Infrastructure.HotUpdate;
using Infrastructure.Common;

public class HotUpdateTest : MonoBehaviour
{
    void Start()
    {
        HotUpdateManager.Instance.StartUpdate(
            cdnRootUrl: "",
            localVersion: "0",
            hotfixDllKey: "HotfixDll",
            aotMetadataKey: null,
            onSuccess: OnHotfixSuccess,
            onError: OnHotfixError,
            entryTypeName: "Hotfix.HotfixEntry",
            entryMethodName: "Run"
        );
    }

    private void OnHotfixSuccess()
    {
        LogUtils.Info("热更全流程执行成功");
    }

    private void OnHotfixError(string errorMsg)
    {
        LogUtils.Error($"热更失败：{errorMsg}");
    }
}