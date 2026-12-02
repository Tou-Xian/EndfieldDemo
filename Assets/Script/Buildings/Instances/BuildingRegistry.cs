using System;
using System.Collections.Generic;
using Endfield.GridBuilding;
using UnityEngine;

namespace Endfield.Buildings
{
    /// <summary>
    /// 一个运行世界中应只使用一个 BuildingRegistry
    /// 它可以同时管理多个 BuildSurfaceDomain
    /// </summary>
    public sealed class BuildingRegistry
    {
        private readonly Dictionary<int, BuildingInstanceData> buildingInstances = new Dictionary<int, BuildingInstanceData>();
        private readonly Dictionary<int, BuildSurfaceDomain> domainsByInstance =  new Dictionary<int, BuildSurfaceDomain>();
        
        private int nextInstanceID;
        private bool idSpaceExhausted;
        
        public int Count => buildingInstances.Count;

        public IReadOnlyCollection<BuildingInstanceData> Instances
        {
            get
            {
                return new List<BuildingInstanceData>(buildingInstances.Values).AsReadOnly();
            }
        }
        
        public BuildingRegistry(int firstInstanceID = 1)
        {
            if (firstInstanceID <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(firstInstanceID));
            }

            nextInstanceID = firstInstanceID;
        }
        
        public bool TryGet(int instanceID, out BuildingInstanceData instance)
        {
            return buildingInstances.TryGetValue(instanceID, out instance);
        }

        /// <summary>
        /// 提交一个已经通过 BuildPlacementValidator 的建筑
        /// 此方法会原子地预留占用并登记实例
        /// </summary>
        public bool TryRegister(BuildSurfaceDomain domain, BuildingDefinition definition, GridCoordinate origin,
            BuildingRotation rotation, IReadOnlyList<GridCoordinate> occupiedCoordinates,
            out BuildingInstanceData instance, out GridCoordinate failedCoordinate)
        {
            instance = null;
            failedCoordinate = default;

            if (definition == null || !definition.IsValid() || (int)rotation < 0 || (int)rotation > 3 ||
                !definition.SupportsRotation(rotation))
            {
                return false;
            }

            if (domain == null || !domain.isActiveAndEnabled || domain.Registry == null || domain.Occupancy == null ||
                !domain.Registry.TryGetDomain(domain.DomainID, out BuildSurfaceDomain registeredDomain) ||
                registeredDomain != domain)
            {
                return false;
            }

            if (!TryGetNextInstanceID(out int instanceID))
            {
                return false;
            }
            
            BuildOccupancyGrid occupancy = domain.Occupancy;

            if (!occupancy.TryReserve(instanceID, occupiedCoordinates, out failedCoordinate))
            {
                return false;
            }

            try
            {
                BuildingInstanceData data = new BuildingInstanceData(instanceID, definition.BuildingID, domain.DomainID, origin, rotation, occupiedCoordinates);
                
                buildingInstances.Add(instanceID, data);
                domainsByInstance.Add(instanceID, domain);

                // 只有占用预留及实例登记都成功后才消耗实例 ID。
                CommitInstanceIDAllocation();
                
                instance = data;
                return true;
            }
            catch 
            {
                buildingInstances.Remove(instanceID);
                domainsByInstance.Remove(instanceID);
                occupancy.Release(instanceID);
                throw;
            }
        }

        /// <summary>
        /// 删除实例并释放其全部网格占用。
        /// </summary>
        public bool TryRemove(int instanceID, out BuildingInstanceData removedInstance)
        {
            removedInstance = null;

            if (!buildingInstances.TryGetValue(instanceID, out BuildingInstanceData instanceData))
            {
                return false;
            }

            if (domainsByInstance.TryGetValue(instanceID, out BuildSurfaceDomain domain) && domain != null && domain.Occupancy != null)
            {
                if (!domain.Occupancy.Release(instanceID))
                {
                    Debug.LogWarning($"Building instance {instanceID} was registered, " + "but its occupancy was already missing.");
                }
            }
            
            buildingInstances.Remove(instanceID);
            domainsByInstance.Remove(instanceID);
            
            instanceData.SetState(BuildingInstanceState.Disabled);
            removedInstance = instanceData;
            
            return true;
        }
        
        public bool TrySetState(int instanceID, BuildingInstanceState state)
        {
            if (state != BuildingInstanceState.Active && state != BuildingInstanceState.Disabled)
            {
                throw new ArgumentOutOfRangeException(nameof(state));
            }

            if (!buildingInstances.TryGetValue(instanceID, out BuildingInstanceData instance))
            {
                return false;
            }

            instance.SetState(state);
            return true;
        }
        
        private bool TryGetNextInstanceID(out int instanceID)
        {
            instanceID = 0;

            if (idSpaceExhausted)
            {
                return false;
            }

            instanceID = nextInstanceID;

            return true;
        }

        private void CommitInstanceIDAllocation()
        {
            if (nextInstanceID == int.MaxValue)
            {
                idSpaceExhausted = true;
            }
            else
            {
                nextInstanceID++;
            }
        }
    }
}
