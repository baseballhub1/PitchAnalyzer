using Microsoft.Data.Sqlite;
using System.Text.Json;

internal sealed partial class PlayerDatabase
{
    internal const int SchemaVersion = 2;
    internal const string EngineVersion = "PitchAnalyzer/11";
    private readonly string path;
    private readonly object gate = new();

    internal PlayerDatabase(string databasePath)
    {
        path = Path.GetFullPath(databasePath);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        using var db = Open();
        Migrate(db);
    }

    private SqliteConnection Open() => Open(path);

    private static SqliteConnection Open(string file,SqliteOpenMode mode=SqliteOpenMode.ReadWriteCreate)
    {
        var db=new SqliteConnection(new SqliteConnectionStringBuilder { DataSource=file,Mode=mode,ForeignKeys=true,Pooling=false,DefaultTimeout=15 }.ToString());
        db.Open();
        return db;
    }

    private static SqliteCommand Command(SqliteConnection db,SqliteTransaction? transaction,string sql,params (string Name,object? Value)[] parameters)
    {
        var command=db.CreateCommand();
        command.Transaction=transaction;
        command.CommandText=sql;
        foreach(var (name,value) in parameters)command.Parameters.AddWithValue("$"+name,value??DBNull.Value);
        return command;
    }

    private static int Run(SqliteConnection db,SqliteTransaction? tx,string sql,params (string,object?)[] values)
    {
        using var command=Command(db,tx,sql,values);
        return command.ExecuteNonQuery();
    }

    private static object? Scalar(SqliteConnection db,SqliteTransaction? tx,string sql,params (string,object?)[] values)
    {
        using var command=Command(db,tx,sql,values);
        return command.ExecuteScalar();
    }

    private T Access<T>(Func<SqliteConnection,T> action)
    {
        lock(gate)
        {
            using var db=Open();
            return action(db);
        }
    }

    private static List<Dictionary<string,object?>> Read(SqliteCommand command)
    {
        using(command)
        using(var reader=command.ExecuteReader())
        {
            var result=new List<Dictionary<string,object?>>();
            while(reader.Read())
            {
                var item=new Dictionary<string,object?>();
                for(int i=0;i<reader.FieldCount;i++)item.Add(reader.GetName(i),reader.IsDBNull(i)?null:reader.GetValue(i));
                result.Add(item);
            }
            return result;
        }
    }

    private static readonly string[] Tables={"Pitchers","TrainingSessions","AnalysisSnapshots","Pitches","Measurements",
        "CoachingReports","VideoFiles","CalibrationSettings","PersonalGoals","AnalysisCache"};

    private static void Migrate(SqliteConnection db)
    {
        Run(db,null,"PRAGMA journal_mode=WAL; PRAGMA synchronous=FULL;");
        using var tx=db.BeginTransaction();
        long version=(long)Scalar(db,tx,"PRAGMA user_version;")!;
        if(version>SchemaVersion)throw new InvalidDataException("This database was created by a newer version.");
        if(version==0)Run(db,tx,"""
            CREATE TABLE Pitchers(id INTEGER PRIMARY KEY,name TEXT NOT NULL,team TEXT,age INTEGER,heightCm REAL,weightKg REAL,
                hand TEXT,pitchStyle TEXT,photo TEXT,notes TEXT,synthetic INTEGER NOT NULL DEFAULT 0);
            CREATE TABLE TrainingSessions(id INTEGER PRIMARY KEY,pitcherId INTEGER NOT NULL REFERENCES Pitchers(id) ON DELETE CASCADE,
                date TEXT NOT NULL,title TEXT NOT NULL,notes TEXT,UNIQUE(id,pitcherId));
            CREATE TABLE AnalysisSnapshots(id INTEGER PRIMARY KEY, externalId TEXT NOT NULL UNIQUE, payload TEXT NOT NULL);
            CREATE TABLE Pitches(id INTEGER PRIMARY KEY,pitcherId INTEGER NOT NULL REFERENCES Pitchers(id) ON DELETE CASCADE,
                sessionId INTEGER,date TEXT NOT NULL,pitchType TEXT NOT NULL,notes TEXT,sourceKey TEXT NOT NULL,
                slot TEXT NOT NULL,source TEXT NOT NULL,engine TEXT NOT NULL,snapshotId INTEGER REFERENCES AnalysisSnapshots(id),
                FOREIGN KEY(sessionId,pitcherId) REFERENCES TrainingSessions(id,pitcherId) ON DELETE CASCADE,UNIQUE(pitcherId,sourceKey));
            CREATE TABLE Measurements(pitchId INTEGER NOT NULL REFERENCES Pitches(id) ON DELETE CASCADE,metric TEXT NOT NULL,
                value REAL,unit TEXT NOT NULL,status TEXT NOT NULL,evidence REAL,method TEXT NOT NULL,basis TEXT NOT NULL,
                comparisonKey TEXT,reason TEXT NOT NULL,PRIMARY KEY(pitchId,metric));
            CREATE TABLE CoachingReports(pitchId INTEGER PRIMARY KEY REFERENCES Pitches(id) ON DELETE CASCADE,payload TEXT NOT NULL);
            CREATE TABLE VideoFiles(pitchId INTEGER PRIMARY KEY REFERENCES Pitches(id) ON DELETE CASCADE,
                fileName TEXT NOT NULL,filePath TEXT,sha256 TEXT);
            CREATE TABLE CalibrationSettings(pitchId INTEGER PRIMARY KEY REFERENCES Pitches(id) ON DELETE CASCADE,
                view TEXT,cameraId TEXT,clockBasis TEXT,captureScale REAL,payload TEXT NOT NULL);
            CREATE TABLE PersonalGoals(id INTEGER PRIMARY KEY,pitcherId INTEGER NOT NULL REFERENCES Pitchers(id) ON DELETE CASCADE,
                title TEXT NOT NULL,metric TEXT NOT NULL,comparisonKey TEXT NOT NULL,operation TEXT NOT NULL,change REAL NOT NULL,
                start TEXT NOT NULL,end TEXT NOT NULL);
            CREATE TABLE AnalysisCache(cacheKey TEXT PRIMARY KEY, payload TEXT NOT NULL, accessed TEXT NOT NULL);
            """);
        if(version<2)Run(db,tx,"""
            CREATE INDEX IX_Pitches_PlayerDate ON Pitches(pitcherId,date DESC,id DESC);
            CREATE INDEX IX_Pitches_SessionDate ON Pitches(sessionId,date DESC,id DESC);
            CREATE INDEX IX_Pitches_Snapshot ON Pitches(snapshotId);
            CREATE INDEX IX_Measurements_Metric ON Measurements(metric,pitchId);
            CREATE INDEX IX_Sessions_Player ON TrainingSessions(pitcherId,date DESC);
            CREATE INDEX IX_Goals_Player ON PersonalGoals(pitcherId,start);
            CREATE INDEX IX_AnalysisCache_Accessed ON AnalysisCache(accessed);
            PRAGMA user_version=2;
            """);
        tx.Commit();
    }

    internal string Backup()
    {
        lock(gate)
        {
            using var source=Open();
            var file=Path.GetTempFileName();
            try
            {
                using var destination=Open(file);
                source.BackupDatabase(destination);
                return file;
            }
            catch { File.Delete(file); throw; }
        }
    }

    internal void Restore(string file)
    {
        lock(gate)
        {
            using var backup=Open(file);
            var originalVersion=(long)Scalar(backup,null,"PRAGMA user_version;")!;
            if(originalVersion is <1 or >SchemaVersion ||
                (string?)Scalar(backup,null,"PRAGMA quick_check;")!="ok" ||
                Scalar(backup,null,"PRAGMA foreign_key_check;")!=null ||
                Tables.Any(t=>Scalar(backup,null,"SELECT name FROM sqlite_master WHERE type='table' AND name=$name;",("name",t))==null))
                throw new InvalidDataException("Invalid or unsupported PitchAnalyzer backup.");
            // Work on the uploaded temporary copy. The live file is replaced in SQLite's backup transaction.
            Migrate(backup);
            using var expected=new SqliteConnection("Data Source=:memory:");
            expected.Open();
            Migrate(expected);
            const string schema="SELECT name,sql FROM sqlite_master WHERE name NOT LIKE 'sqlite_%' ORDER BY name";
            var expectedSchema=Read(Command(expected,null,schema)).Select(r=>(r["name"],r["sql"]));
            var suppliedSchema=Read(Command(backup,null,schema)).Select(r=>(r["name"],r["sql"]));
            if(!suppliedSchema.SequenceEqual(expectedSchema))throw new InvalidDataException("Backup schema does not match PitchAnalyzer.");
            using var live=Open();
            backup.BackupDatabase(live);
        }
    }

    internal string ExportAll()
    {
        return Access(db=>
        {
            var file=Path.GetTempFileName();
            try
            {
                using var output=File.Create(file);
                using var writer=new Utf8JsonWriter(output);
                writer.WriteStartObject();
                writer.WriteNumber("schemaVersion",SchemaVersion);
                foreach(var table in Tables.Where(t=>t!="AnalysisCache"))
                {
                    writer.WriteStartArray(table);
                    using var command=Command(db,null,"SELECT * FROM "+table);
                    using var reader=command.ExecuteReader();
                    while(reader.Read())
                    {
                        writer.WriteStartObject();
                        for(int i=0;i<reader.FieldCount;i++)
                        {
                            writer.WritePropertyName(reader.GetName(i));
                            JsonSerializer.Serialize(writer,reader.IsDBNull(i)?null:reader.GetValue(i));
                        }
                        writer.WriteEndObject();
                        if(writer.BytesPending>128*1024)writer.Flush();
                    }
                    writer.WriteEndArray();
                }
                writer.WriteEndObject();
                return file;
            }
            catch { File.Delete(file); throw; }
        });
    }
}
