using UnityEngine;

namespace Endfield.GridBuilding
{
    /// <summary>
    /// Terrain采样器
    /// </summary>
    public sealed class TerrainSurfaceSampler : IBuildSurfaceSampler
    {
        private  readonly Terrain terrain;

        public TerrainSurfaceSampler(Terrain terrain)
        {
            this.terrain = terrain;
        }

        public SurfaceSample Sample(Vector3 position)
        {
            if (terrain == null || !terrain.isActiveAndEnabled || terrain.terrainData == null)
            {
                return SurfaceSample.Invalid;
            }
            
            TerrainData terrainData = terrain.terrainData;
            Vector3 terrainPosition = terrain.transform.position;
            Vector3 terrainSize = terrainData.size;
            
            float normalizedX = (position.x - terrainPosition.x) /  terrainSize.x;
            float normalizedZ = (position.z - terrainPosition.z) /  terrainSize.z;

            if (normalizedX < 0f || normalizedX > 1f || normalizedZ < 0f || normalizedZ > 1f)
            {
                return SurfaceSample.Invalid;
            }
            
            float height = terrain.SampleHeight(position) + terrainPosition.y;
            
            Vector3 localNormal = terrainData.GetInterpolatedNormal(normalizedX, normalizedZ);
            Vector3 worldNormal = terrain.transform.TransformDirection(localNormal).normalized;
            Vector3 point = new Vector3(position.x, height, position.z);
            
            return new SurfaceSample(point, worldNormal, height, -1, true);
        }
    }
}