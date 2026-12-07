using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;

public class AddressablesTest : MonoBehaviour
{
    private GameObject _testCube;

    void Update()
    {
        // 按 A 加载并实例化预制体
        if (Input.GetKeyDown(KeyCode.A))
        {
            if (_testCube != null) return;
            LoadTestCube();
        }

        // 按 D 销毁物体并释放资源
        if (Input.GetKeyDown(KeyCode.D))
        {
            if (_testCube == null) return;
            ReleaseTestCube();
        }
    }

    private void LoadTestCube()
    {
        // 使用资源完整的可寻址地址
        AsyncOperationHandle<GameObject> handle = Addressables.InstantiateAsync("Assets/prefab/TestCube.prefa");
        
        handle.Completed += op =>
        {
            if (op.Status == AsyncOperationStatus.Succeeded)
            {
                _testCube = op.Result;
                _testCube.transform.position = Vector3.zero;
                Debug.Log("✅ Addressables 加载成功，Cube 已生成");
            }
            else
            {
                Debug.LogError("❌ 加载失败：" + op.OperationException);
            }
        };
    }

    private void ReleaseTestCube()
    {
        Addressables.ReleaseInstance(_testCube);
        _testCube = null;
        Debug.Log("✅ 物体已销毁，资源引用已释放");
    }
}