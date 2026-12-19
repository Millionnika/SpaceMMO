using System;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using Stopwatch = System.Diagnostics.Stopwatch;

namespace SpaceMMO
{
    // Opt-in headless run. Uses live simulation and packet writer, without sockets or rendering.
    internal static class SectorBenchmark
    {
        private const int Clients = 8, Warmup = 100, Samples = 500;

        public static void Run(FlightAuthority world, PrototypeNetwork network, Func<byte,int,FlightAuthority> create,
            int hullCount, Vector2 size, Action<Vector2[],DefenseConfig[]> configure, DefenseConfig[] presets)
        {
            Debug.Log($"BENCH cpu={SystemInfo.processorType} dt={Time.fixedDeltaTime} ships={Clients}");
            foreach (int total in new[] { 100, 300, 500, 1000, 2000, 4000 })
            {
                var centers = new Vector2[total / 2];
                var types = new DefenseConfig[centers.Length];
                var rng = new System.Random(42);
                for (int i = 0; i < centers.Length; i++)
                {
                    centers[i] = new Vector2((float)rng.NextDouble() - .5f, (float)rng.NextDouble() - .5f) * size;
                    types[i] = presets[i % presets.Length];
                }
                centers[0] = Vector2.zero;
                configure(centers, types);
                var fleet = new SectorFleet(world, create, Clients);
                for (int i = 0; i < Clients; i++)
                {
                    fleet.Connect((ulong)i + 1, (byte)(i % hullCount), false);
                    var ship = fleet.Ships[i];
                    ship.ClaimCaptain(ship.HostPlayerId, ship.CaptainConsole);
                    ship.SetAutoRetarget(ship.HostPlayerId, true);
                    ship.SetDestination(ship.HostPlayerId, Quaternion.Euler(0,0,360f*i/Clients) * Vector3.up * 45, false);
                }
                var ticks = new double[Samples];
                long bytes = 0, before = 0, memory = 0;
                int maxPacket = 0, packets = 0, overBudget = 0;
                double sum = 0;
                for (int frame = -Warmup; frame < Samples; frame++)
                {
                    if (frame == 0)
                    {
                        memory = GC.GetTotalMemory(true);
                        before = GC.GetAllocatedBytesForCurrentThread();
                    }
                    long start = Stopwatch.GetTimestamp();
                    world.StepFleet(Time.fixedDeltaTime, fleet.Ships);
                    if (frame % 5 == 0 || frame % 5 == 2)
                    {
                        foreach (var member in fleet.Clients.Values)
                        {
                            var ship = member.Ship;
                            if (!ship.Combat.AutoFire && ship.PilotTarget != 0)
                                ship.SetAutoFire(member.Player, true);
                            using var writer = new FastBufferWriter(1200, Allocator.Temp, 60000);
                            network.WriteSnapshot(writer, member, fleet.Ships);
                            if (frame < 0) continue;
                            bytes += writer.Length;
                            maxPacket = Math.Max(maxPacket, writer.Length);
                            packets++;
                        }
                    }
                    if (frame < 0) continue;
                    ticks[frame] = (Stopwatch.GetTimestamp() - start) * 1000d / Stopwatch.Frequency;
                    if (ticks[frame] > 1000 * Time.fixedDeltaTime) overBudget++;
                    sum += ticks[frame];
                }
                long alloc = GC.GetAllocatedBytesForCurrentThread() - before;
                Array.Sort(ticks);
                int kills = 0;
                foreach (var ship in fleet.Ships) kills += ship.DronesDestroyed;
                Debug.Log($"BENCH mobs={total} avg={sum/Samples:F3} p95={ticks[Samples * 95 / 100 - 1]:F3} max={ticks[Samples - 1]:F3} late={overBudget} " +
                    $"managedMiB={memory/1048576d:F2} alloc={alloc} bytesPerClientSec={bytes*20/packets} peakPacket={maxPacket} kills={kills}");
                fleet.Clear();
            }
        }
    }
}
