using RimWorld;
using Verse;
using UnityEngine;
using HarmonyLib;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using System;

[StaticConstructorOnStartup]
internal static class HarmonyStartup
{
  static HarmonyStartup()
  {
    var harmony = new Harmony("BigS.StorageStats");
    harmony.PatchAll(Assembly.GetExecutingAssembly());
  }
}


[HarmonyPatch(typeof(MainTabWindow_Inspect), nameof(MainTabWindow_Inspect.ShouldShowPaneContents), MethodType.Getter)]
internal static class PaneShouldShowPatch
{
  public static void Postfix(ref bool __result)
  {
    if (StorageStatsMod.TryGetSelectedStorages())
    {
      __result = true;
    }

  }
}

[HarmonyPatch(typeof(MainTabWindow_Inspect), nameof(MainTabWindow_Inspect.DoPaneContents))]
internal static class InspectPaneDrawPatch
{
  public static bool Prefix(Rect rect)
  {
    if (StorageStatsMod.TryGetSelectedStorages())
    {
      LoadedModManager.GetMod<StorageStatsMod>().DoPaneContentsForStorages(rect);
      return false; // = skip original method
    }
    else
    {
      return true;  // = do original method
    }

  }
}

public class Settings : ModSettings
{

  public bool contentsSortAlphabetical = true;
  public enum ContentsViewList
  {
    never,
    always,
    whenLong
  }
  public string contentsViewList = ContentsViewList.whenLong.ToString();

  // This writes settings to file ???
  public override void ExposeData()
  {
    Scribe_Values.Look(ref contentsSortAlphabetical, "contentsSortAlphabetical");
    Scribe_Values.Look(ref contentsViewList, "contentsViewList");
    base.ExposeData();
  }
}

public class StorageStatsMod : Mod
{
  Settings settings;
  public StorageStatsMod(ModContentPack content) : base(content)
  {
    this.settings = GetSettings<Settings>();


  }
  public override string SettingsCategory()
  {
    return "Storage Stats";
  }
  public override void DoSettingsWindowContents(Rect inRect)
  {
    Listing_Standard listing = new();
    listing.Begin(inRect);

    listing.CheckboxLabeled("Sort storage contents alphabetically", ref settings.contentsSortAlphabetical, "Sort storage contents alphabetically in the inspect pane");

    listing.Label("Show storage contents as a list");
    if (listing.RadioButton("Never", settings.contentsViewList == Settings.ContentsViewList.never.ToString(), tabIn: 12f))
    {
      settings.contentsViewList = Settings.ContentsViewList.never.ToString();
    }

    if (listing.RadioButton("When there are many", settings.contentsViewList == Settings.ContentsViewList.whenLong.ToString(), tabIn: 12f))
    {
      settings.contentsViewList = Settings.ContentsViewList.whenLong.ToString();
    }

    if (listing.RadioButton("Always", settings.contentsViewList == Settings.ContentsViewList.always.ToString(), tabIn: 12f))
    {
      settings.contentsViewList = Settings.ContentsViewList.always.ToString();
    }

    listing.End();
    base.DoSettingsWindowContents(inRect);
  }





  public static bool TryGetSelectedStorages()
  {
    var objects = Find.Selector.SelectedObjects;
    return objects.Count != 0 && objects.All(x => x is Zone_Stockpile || x is Building_Storage);
  }

  public void DoPaneContentsForStorages(Rect rect)
  {
    Widgets.BeginGroup(rect);
    InspectPaneFiller.DrawInspectString(GetStorageInspectString(), rect.AtZero());
    Widgets.EndGroup();
  }

  public string GetStorageInspectString()
  {
    var selectedStorages = Find.Selector.SelectedObjects;

    var map = Find.CurrentMap;
    if (map == null)
    {
      return "map is null????? idk what happened but this is some kinda bug";
    }

    var things = new System.Collections.Generic.HashSet<Thing>();
    var capacities = new System.Collections.Generic.Dictionary<IntVec3, int>();
    var storageGroups = new System.Collections.Generic.HashSet<StorageGroup>();
    foreach (var target in selectedStorages)
    {
      SlotGroup slotGroup;
      IEnumerable<IntVec3> cells;
      if (target is Zone_Stockpile zone)
      {
        slotGroup = zone.GetSlotGroup();
        cells = zone.AllSlotCells();
      }
      else if (target is Building_Storage building)
      {
        slotGroup = building.GetSlotGroup();
        cells = building.AllSlotCells();
        if (building.storageGroup != null)
        {
          storageGroups.Add(building.storageGroup);
        }
      }
      else
      {
        return "";
      }

      if (slotGroup != null)
      {
        things.AddRange(slotGroup.HeldThings);
      }
      foreach (var cell in cells)
      {
        var cellCapacity = cell.GetMaxItemsAllowedInCell(map);
        if (!capacities.TryGetValue(cell, out var currentCapacity) || cellCapacity > currentCapacity)
        {
          capacities[cell] = cellCapacity;
        }
      }
    }


    var occupiedByCell = things
      .Where(thing => thing.Spawned)
      .GroupBy(thing => thing.Position)
      .ToDictionary(cellGroup => cellGroup.Key, cellGroup => cellGroup.Count());
    var emptySlots = capacities.Sum(slot =>
    {
      occupiedByCell.TryGetValue(slot.Key, out var occupied);
      return System.Math.Max(0, slot.Value - occupied);
    });
    var contents = things
      .GroupBy(thing => thing.def)
      .Select(itemGroup =>
      {
        var count = itemGroup.Sum(thing => thing.stackCount);
        if (count == 1)
        {
          return $"{itemGroup.First().LabelShortCap.CapitalizeFirst()}";
        }
        else
        {
          return $"{itemGroup.Key.label.CapitalizeFirst()} x{count}";
        }
      })
      .ToList();
    if (this.settings.contentsSortAlphabetical)
    {
      contents.Sort();
    }

    var sb = new StringBuilder();

    if (storageGroups.Count != 0)
    {
      var groupStrings = storageGroups.Select(group =>
      {
        var groupString = new StringBuilder();
        groupString.Append(group.RenamableLabel.CapitalizeFirst());
        if (group.MemberCount > 1)
        {
          groupString.Append($" ({"NumBuildings".Translate(group.MemberCount)})");
        }
        else
        {
          groupString.Append($" ({"OneBuilding".Translate()})");
        }
        return groupString.ToString();
      });
      sb.AppendLineIfNotEmpty();
      sb.Append($"{"StorageGroupLabel".Translate()}: {string.Join(", ", groupStrings)}");
    }

    sb.AppendLineIfNotEmpty();
    sb.Append($"Empty slots: {emptySlots}");

    if (contents.Count != 0)
    {
      var newContentsString = "StoresThings".Translate() + ": " + string.Join(", ", contents);
      sb.AppendLineIfNotEmpty();
      sb.Append("StoresThings".Translate() + ": ");
      if (settings.contentsViewList == Settings.ContentsViewList.always.ToString() || (settings.contentsViewList == Settings.ContentsViewList.whenLong.ToString() && contents.Count > 15))
      {
        sb.AppendLineIfNotEmpty();
        sb.Append(string.Join("\n", contents.Select(x => "  - " + x)));
      }
      else
      {
        sb.Append(string.Join(", ", contents));
      }

    }

    return sb.ToString();
  }

}


