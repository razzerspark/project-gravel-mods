using System;using System.Collections.Generic;
namespace ProjectGravel{
public class ActivityEvent {
    public string Id;            // unique, made by the store when empty
    public DateTime Utc;         // when it happened, in UTC
    public string Session;       // id of the hosting session, "" if none
    public string Type;          // one of ActivityTypes.All
    public string Player;        // display name, "" if none
    public string Vehicle;       // vehicle name, "" if none
    public string FleetNumber;   // for example EX01, "" if none
    public string Result;        // "ok", "blocked" or "failed"
    public string Reason;        // plain words, "" if none
    public string Admin;         // who did it, for host actions, else ""
}
public static class ActivityTypes {
    public static readonly string[] All = { "spawn", "blocked", "q_request", "q_failed", "return", "recovery", "owner_change", "join", "leave", "permission_change", "restriction", "cleanup", "protection", "lockdown", "config_change", "message", "mod_error" };
}}