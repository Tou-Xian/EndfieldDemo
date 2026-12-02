using System;
using UnityEngine;

namespace Endfield.Buildings
{
    /// <summary>
    /// 建筑分类可组合，仅用于检索与展示；具体能力由功能模块定义。
    /// 已发布的数值保持稳定，以兼容序列化资产。
    /// </summary>
    [Flags]
    public enum BuildingCategory
    {
        [InspectorName("未分类")] None = 0,
        [InspectorName("采集")] Extraction = 1 << 0,
        [InspectorName("加工")] Processing = 1 << 1,
        [InspectorName("合成")] Synthesis = 1 << 2,
        [InspectorName("仓储")] Storage = 1 << 3,
        [InspectorName("物流")] Logistics = 1 << 4,
        [InspectorName("供电")] Power = 1 << 5,
        [InspectorName("防御")] Defense = 1 << 6,
        [InspectorName("滑索")] Zipline = 1 << 7,
        All = Extraction | Processing | Synthesis | Storage | Logistics | Power | Defense | Zipline,
    }
}
