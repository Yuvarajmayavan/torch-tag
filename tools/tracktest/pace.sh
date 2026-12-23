#!/bin/sh
# needs the .NET SDK 8 (dotnet). With any word behind it: every step in between
cd "$(dirname "$0")" && R="$PWD/../../unity/Assets/Scripts/Runtime" && D=$(mktemp -d) && cat > "$D/pace.csproj" <<X
<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net8.0</TargetFramework><EnableDefaultCompileItems>false</EnableDefaultCompileItems><Nullable>disable</Nullable><NoWarn>CS0649;CS0169;CS8981</NoWarn></PropertyGroup>
<ItemGroup><Compile Include="$PWD/Pace.cs;$R/Pace.cs;$R/AutoSmooth.cs" /></ItemGroup></Project>
X
DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1 dotnet run --project "$D/pace.csproj" -- $1; E=$?; rm -rf "$D"; exit $E
