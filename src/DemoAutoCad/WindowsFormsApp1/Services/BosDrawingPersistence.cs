using Autodesk.AutoCAD.DatabaseServices;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;
using Pt.Models;

namespace Pt.Services
{
    /// <summary>Stores BOS metadata in the drawing Named Objects Dictionary.</summary>
    public static class BosDrawingPersistence
    {
        private const string NodKey = "PT_BOS_DATA_V1";
        private const int ChunkSize = 250;

        public static void Save(Transaction transaction, Database database, IEnumerable<BosDrawingRecord> records)
        {
            if (transaction == null) throw new ArgumentNullException(nameof(transaction));
            if (database == null) throw new ArgumentNullException(nameof(database));
            var data = Read(transaction, database) ?? new BosDrawingData();
            var merged = (data.Records ?? new List<BosDrawingRecord>())
                .Where(r => r != null && r.EntityHandle != 0)
                .ToDictionary(r => r.EntityHandle, r => r);
            foreach (var record in records ?? Enumerable.Empty<BosDrawingRecord>())
            {
                if (record != null && record.EntityHandle != 0)
                    merged[record.EntityHandle] = record;
            }
            data.Records = merged.Values.OrderBy(r => r.BosNumber).ThenBy(r => r.RecordType).ToList();

            var json = new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Serialize(data);
            var nod = (DBDictionary)transaction.GetObject(database.NamedObjectsDictionaryId, OpenMode.ForWrite);
            Xrecord xrecord;
            if (nod.Contains(NodKey))
                xrecord = (Xrecord)transaction.GetObject(nod.GetAt(NodKey), OpenMode.ForWrite);
            else
            {
                xrecord = new Xrecord();
                nod.SetAt(NodKey, xrecord);
                transaction.AddNewlyCreatedDBObject(xrecord, true);
            }

            var buffer = new ResultBuffer();
            for (var offset = 0; offset < json.Length; offset += ChunkSize)
                buffer.Add(new TypedValue(1000, json.Substring(offset, Math.Min(ChunkSize, json.Length - offset))));
            xrecord.Data = buffer;
        }

        public static BosDrawingData Load(Transaction transaction, Database database)
        {
            if (transaction == null) throw new ArgumentNullException(nameof(transaction));
            if (database == null) throw new ArgumentNullException(nameof(database));
            return Read(transaction, database) ?? new BosDrawingData();
        }

        private static BosDrawingData Read(Transaction transaction, Database database)
        {
            var nod = (DBDictionary)transaction.GetObject(database.NamedObjectsDictionaryId, OpenMode.ForRead);
            if (!nod.Contains(NodKey)) return null;
            var xrecord = transaction.GetObject(nod.GetAt(NodKey), OpenMode.ForRead) as Xrecord;
            if (xrecord?.Data == null) return null;
            var json = new StringBuilder();
            foreach (TypedValue value in xrecord.Data)
                if (value.TypeCode == 1000 && value.Value is string part) json.Append(part);
            if (json.Length == 0) return null;
            try
            {
                var data = new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Deserialize<BosDrawingData>(json.ToString());
                if (data == null || data.SchemaVersion != 1 || data.Records == null) return null;
                return data;
            }
            catch
            {
                return null;
            }
        }
    }
}
