#!/bin/sh
set -e

RIMWORLD_DIR=~/.steam/steam/steamapps/common/RimWorld

dotnet build Source/StorageStats.csproj /property:Configuration=Release
rm -rf $RIMWORLD_DIR/Mods/BigS.StorageStats
mkdir -p $RIMWORLD_DIR/Mods/BigS.StorageStats
cp -r ./About ./Assemblies ./Patches $RIMWORLD_DIR/Mods/BigS.StorageStats
steam-run $RIMWORLD_DIR/RimWorld
