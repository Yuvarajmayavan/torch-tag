#!/bin/sh
cd "$(dirname "$0")" && R=../../unity/Assets/Scripts/Runtime && mcs -langversion:latest -out:/tmp/lineup.exe Shim.cs LineUpTest.cs $R/LineUp.cs && mono /tmp/lineup.exe
