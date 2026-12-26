using System;using System.Collections.Generic;
namespace ProjectGravel{
public class VehicleInfo {
    public int Number;           // its number on the site
    public string VehicleId;     // for example "excavator"
    public string Name;          // for example "Excavator"
    public string OwnerKey;      // the owner's player key, "" if none
    public bool? Occupied, Moving, Attached, Loaded;   // null = the game did not tell us
    public bool Protected, OwnerOnline, FromMod, IsQVehicle;
    public DateTime? LastUsedUtc;                       // null = not known
}}