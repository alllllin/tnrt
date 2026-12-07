using UnityEngine;

public class CameraFollow : MonoBehaviour
{
    [Header("跟随目标")]
    public Transform target;

    [Header("跟随设置")]
    [Tooltip("1=瞬间跟随，越小越平滑")]
    public float smoothness = 1f;

    [Header("X轴边界")]
    public float xMin = -10f;
    public float xMax = 10f;

    [Header("相机固定坐标")]
    public float fixedY = 0f;
    public float fixedZ = -10f;

    private void LateUpdate()
    {
        if (target == null) return;

        // 仅X轴跟随，Y、Z固定
        Vector3 targetPos = new Vector3(target.position.x, fixedY, fixedZ);
        
        // X轴边界钳制
        targetPos.x = Mathf.Clamp(targetPos.x, xMin, xMax);

        // 平滑移动
        transform.position = Vector3.Lerp(transform.position, targetPos, smoothness);
    }
}

//测试结果记录一下：
//角色的边界：x分别是-16和16，y分别是-4.8和1.5
//相机的边界：x分别是-7.8和7.1