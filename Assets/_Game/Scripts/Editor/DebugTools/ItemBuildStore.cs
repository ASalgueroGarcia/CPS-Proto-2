using System;
using System.Collections.Generic;
using UnityEditor;

/// <summary>
/// Named sets of items saved from the items window. In UserSettings, so each person keeps their
/// own and nothing reaches the repo.
/// </summary>
[FilePath("UserSettings/DebugItemBuilds.asset", FilePathAttribute.Location.ProjectFolder)]
public class ItemBuildStore : ScriptableSingleton<ItemBuildStore>
{
    [Serializable]
    public class ItemBuild
    {
        public string name;
        public List<string> itemGuids = new List<string>();
    }

    public List<ItemBuild> builds = new List<ItemBuild>();

    /// <summary>Saves a build. One with the same name is replaced.</summary>
    public void Put(string buildName, IEnumerable<PowerUpData> items)
    {
        var build = new ItemBuild { name = buildName };
        foreach (PowerUpData item in items)
        {
            string guid = AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(item));
            if (!string.IsNullOrEmpty(guid) && !build.itemGuids.Contains(guid)) build.itemGuids.Add(guid);
        }

        int index = builds.FindIndex(other => other.name == buildName);
        if (index >= 0) builds[index] = build;
        else builds.Add(build);
        Save(true);
    }

    public void Delete(ItemBuild build)
    {
        builds.Remove(build);
        Save(true);
    }

    /// <summary>The items of a build that still exist.</summary>
    public static List<PowerUpData> ItemsOf(ItemBuild build)
    {
        var items = new List<PowerUpData>();
        foreach (string guid in build.itemGuids)
        {
            var item = AssetDatabase.LoadAssetAtPath<PowerUpData>(AssetDatabase.GUIDToAssetPath(guid));
            if (item != null) items.Add(item);
        }
        return items;
    }
}
