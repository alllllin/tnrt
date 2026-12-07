/// <summary>
/// 泛型单例基类
/// 所有全局管理器继承即可自动获得单例能力
/// </summary>
/// <typeparam name="T">子类类型</typeparam>

//缺陷：MonoBehaviour 不能用 new() 来实例化，所以没办法继承此单例基类。
namespace Infrastructure.Common
{
    
public abstract class Singleton<T> where T : Singleton<T>, new()
{
    private static T _instance;
    public static T Instance
    {
        get
        {
            if (_instance == null)
                _instance = new T();
            return _instance;
        }
    }
}

}