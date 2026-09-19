using Endfield.GridBuilding;
using UnityEngine;

namespace Endfield.GridBuilding
{
    /// <summary>
    /// 建造采样器接口
    /// 输入：世界空间采样位置
    /// 输出：SurfaceSample
    /// </summary>
    public interface IBuildSurfaceSampler
    {
        SurfaceSample Sample(Vector3 worldPosition);
    }
}
