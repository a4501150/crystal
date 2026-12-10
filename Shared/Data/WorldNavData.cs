namespace Shared.Data
{
    public sealed class WorldNavMapNode
    {
        public int MapIndex;
        public string FileName = string.Empty;
        public string Title = string.Empty;
        public int BigMap;
        public int MiniMap;

        public WorldNavMapNode() { }

        public WorldNavMapNode(BinaryReader reader)
        {
            MapIndex = reader.ReadInt32();
            FileName = reader.ReadString();
            Title = reader.ReadString();
            BigMap = reader.ReadInt32();
            MiniMap = reader.ReadInt32();
        }

        public void Save(BinaryWriter writer)
        {
            writer.Write(MapIndex);
            writer.Write(FileName ?? string.Empty);
            writer.Write(Title ?? string.Empty);
            writer.Write(BigMap);
            writer.Write(MiniMap);
        }
    }

    public sealed class WorldNavPortalEdge
    {
        public int SourceMapIndex;
        public int SourceX;
        public int SourceY;
        public int DestMapIndex;
        public int DestX;
        public int DestY;
        public bool NeedHole;
        public bool NeedMove;
        public int ConquestIndex;

        public WorldNavPortalEdge() { }

        public WorldNavPortalEdge(BinaryReader reader)
        {
            SourceMapIndex = reader.ReadInt32();
            SourceX = reader.ReadInt32();
            SourceY = reader.ReadInt32();
            DestMapIndex = reader.ReadInt32();
            DestX = reader.ReadInt32();
            DestY = reader.ReadInt32();
            NeedHole = reader.ReadBoolean();
            NeedMove = reader.ReadBoolean();
            ConquestIndex = reader.ReadInt32();
        }

        public void Save(BinaryWriter writer)
        {
            writer.Write(SourceMapIndex);
            writer.Write(SourceX);
            writer.Write(SourceY);
            writer.Write(DestMapIndex);
            writer.Write(DestX);
            writer.Write(DestY);
            writer.Write(NeedHole);
            writer.Write(NeedMove);
            writer.Write(ConquestIndex);
        }
    }

    public sealed class WorldNavNpcNode
    {
        public int NpcIndex;
        public uint ObjectID;
        public string Name = string.Empty;
        public int MapIndex;
        public int X;
        public int Y;
        public bool CanTeleportTo;

        public WorldNavNpcNode() { }

        public WorldNavNpcNode(BinaryReader reader)
        {
            NpcIndex = reader.ReadInt32();
            ObjectID = reader.ReadUInt32();
            Name = reader.ReadString();
            MapIndex = reader.ReadInt32();
            X = reader.ReadInt32();
            Y = reader.ReadInt32();
            CanTeleportTo = reader.ReadBoolean();
        }

        public void Save(BinaryWriter writer)
        {
            writer.Write(NpcIndex);
            writer.Write(ObjectID);
            writer.Write(Name ?? string.Empty);
            writer.Write(MapIndex);
            writer.Write(X);
            writer.Write(Y);
            writer.Write(CanTeleportTo);
        }
    }

    public sealed class WorldNavMonsterSpawn
    {
        public int MonsterIndex;
        public string MonsterName = string.Empty;
        public int MapIndex;
        public int X;
        public int Y;

        public WorldNavMonsterSpawn() { }

        public WorldNavMonsterSpawn(BinaryReader reader)
        {
            MonsterIndex = reader.ReadInt32();
            MonsterName = reader.ReadString();
            MapIndex = reader.ReadInt32();
            X = reader.ReadInt32();
            Y = reader.ReadInt32();
        }

        public void Save(BinaryWriter writer)
        {
            writer.Write(MonsterIndex);
            writer.Write(MonsterName ?? string.Empty);
            writer.Write(MapIndex);
            writer.Write(X);
            writer.Write(Y);
        }
    }

    public sealed class WorldNavGraphData
    {
        public List<WorldNavMapNode> Maps = new List<WorldNavMapNode>();
        public List<WorldNavPortalEdge> Portals = new List<WorldNavPortalEdge>();
        public List<WorldNavNpcNode> Npcs = new List<WorldNavNpcNode>();
        public List<WorldNavMonsterSpawn> Spawns = new List<WorldNavMonsterSpawn>();

        public WorldNavGraphData() { }

        public WorldNavGraphData(BinaryReader reader)
        {
            int count = reader.ReadInt32();
            Maps = new List<WorldNavMapNode>(count);
            for (int i = 0; i < count; i++) Maps.Add(new WorldNavMapNode(reader));

            count = reader.ReadInt32();
            Portals = new List<WorldNavPortalEdge>(count);
            for (int i = 0; i < count; i++) Portals.Add(new WorldNavPortalEdge(reader));

            count = reader.ReadInt32();
            Npcs = new List<WorldNavNpcNode>(count);
            for (int i = 0; i < count; i++) Npcs.Add(new WorldNavNpcNode(reader));

            count = reader.ReadInt32();
            Spawns = new List<WorldNavMonsterSpawn>(count);
            for (int i = 0; i < count; i++) Spawns.Add(new WorldNavMonsterSpawn(reader));
        }

        public void Save(BinaryWriter writer)
        {
            writer.Write(Maps.Count);
            foreach (var m in Maps) m.Save(writer);

            writer.Write(Portals.Count);
            foreach (var p in Portals) p.Save(writer);

            writer.Write(Npcs.Count);
            foreach (var n in Npcs) n.Save(writer);

            writer.Write(Spawns.Count);
            foreach (var s in Spawns) s.Save(writer);
        }
    }
}
