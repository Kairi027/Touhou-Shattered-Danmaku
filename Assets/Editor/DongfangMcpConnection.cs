// 配置 Unity 编辑器中的 MCP 连接，供开发工具访问编辑器。
using UnityEditor;
using MCPForUnity.Editor.Services;

[InitializeOnLoad]
public static class DongfangMcpConnection
{
    static DongfangMcpConnection()
    {
        EditorApplication.delayCall += Configure;
    }

    static void Configure()
    {
        EditorConfigurationCache.Instance.SetUseHttpTransport(false);
        if (!EditorApplication.isCompiling && !EditorApplication.isUpdating)
            _ = MCPServiceLocator.Bridge.StartAsync();
    }
}
