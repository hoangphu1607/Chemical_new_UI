using System;
using System.Collections.Generic;
using SQLite;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Weigh_Chemical_LVL.DataModels;
using SQLitePCL;

namespace Weigh_Chemical_LVL.Database
{
//AI Edit: Bổ sung hàm lưu một lần cân kèm thông tin đợt cân.
//AI Edit: Bổ sung hàm lấy danh sách hoặc tổng Weight theo BatchKey.
//AI Edit: Bổ sung hàm xóa toàn bộ dữ liệu tạm sau khi SQL Server lưu thành công.
//AI Edit: Không dùng Select() tổng quát để cộng tất cả dữ liệu trong database.

/*SavePartialWeight(...)
GetPartialTotal(batchKey)
GetPartialWeights(batchKey)
DeletePartialWeights(batchKey)*/
    public class ExtraWeighPlan
    {
        [PrimaryKey] public string PlanKey { get; set; }
        public string Scope { get; set; }
        public string ChemicalID { get; set; }
        public string ChemicalName { get; set; }
        public int BatchNo { get; set; }
        public int LotStart { get; set; }
        public decimal TargetKg { get; set; }
        public string RecipeSignature { get; set; }
    }

    public class DataLocal
    {
        static DataLocal  _instant;

        public static DataLocal Instant { 
            get
            {
                return _instant ?? new DataLocal();
            }
        }
        public DataLocal()
        {

        }
        SQLiteConnection OpenConnection()
        {
            try
            {
                
                return new SQLiteConnection("data.db");
            }
            catch (Exception ex)
            {

                Weigh_Chemical_LVL.Cls.DiagnosticMessageBox.Show(ex.ToString() +"\n\nINNER:\n" +ex.InnerException?.ToString());
                return null;
            }
        }
        public void CreateTable()
        {

            using (var db = OpenConnection())
            {
                //Create table in here
                db.CreateTable<TempSaveScale>();
            }

        }

        public List<ExtraWeighPlan> GetExtraPlans(string scope)
        {
            using(var db=OpenConnection())
            {
                db.CreateTable<ExtraWeighPlan>();
                return db.Table<ExtraWeighPlan>().Where(p=>p.Scope==scope).OrderBy(p=>p.BatchNo).ToList();
            }
        }
        public void SaveExtraPlans(IEnumerable<ExtraWeighPlan> plans)
        {
            using(var db=OpenConnection())
            {
                db.CreateTable<ExtraWeighPlan>();
                db.RunInTransaction(()=>{foreach(var plan in plans)db.Insert(plan);});
            }
        }

        public void DeleteExtraPlans(string scope,string chemicalId,int lotStart)
        {
            using(var db=OpenConnection())
            {
                db.CreateTable<ExtraWeighPlan>();
                var rows=db.Table<ExtraWeighPlan>().Where(p=>p.Scope==scope&&p.ChemicalID==chemicalId&&p.LotStart==lotStart).ToList();
                db.RunInTransaction(()=>{foreach(var row in rows)db.Delete(row);});
            }
        }

        public void DeleteData()
        {
            using (var data = OpenConnection())
            {
                try
                {
                    // Delete
                    data.Execute("DELETE FROM TempSaveScale;");

                    // Reset (AUTOINCREMENT) = 0
                    data.Execute("DELETE FROM sqlite_sequence WHERE name='TempSaveScale';");
                }
                catch (Exception xx)
                {
                    throw;
                }
            }
        }
        public void InsertOneByeOne(TempSaveScale data)
        {
            using(var db = OpenConnection()) { db.Insert(data); }
        }

        //AI Edit: Lưu một lần cân thuộc một batch, không lưu chung với batch khác.
        public void SavePartialWeight(TempSaveScale data)
        {
            if (data == null)
                throw new ArgumentNullException(nameof(data));

            if (string.IsNullOrWhiteSpace(data.BatchKey))
                throw new ArgumentException("BatchKey không được để trống.", nameof(data));

            if (data.CreatedAt == DateTime.MinValue)
                data.CreatedAt = DateTime.Now;

            using (var db = OpenConnection())
            {
                db.Insert(data);
            }
        }

        //AI Edit: Lấy các lần cân theo batch, không lấy toàn bộ bảng SQLite.
        public List<TempSaveScale> GetPartialWeights(string batchKey)
        {
            ValidateBatchKey(batchKey);

            using (var db = OpenConnection())
            {
                return db.Table<TempSaveScale>()
                    .Where(item => item.BatchKey == batchKey)
                    .OrderBy(item => item.LanCanHienTai)
                    .ThenBy(item => item.Id)
                    .ToList();
            }
        }

        //AI Edit: Tính tổng trọng lượng tạm của đúng một batch.
        public decimal GetPartialTotal(string batchKey)
        {
            return GetPartialWeights(batchKey).Sum(item => item.Weight);
        }

        //AI Edit: Đếm số lần đã lưu của đúng một batch.
        public int GetPartialCount(string batchKey)
        {
            return GetPartialWeights(batchKey).Count;
        }

        //AI Edit: Kiểm tra các lượt (BatchNo) trong cùng LotStart Cân thêm có còn cân tạm SQLite hay không.
        public bool HasPartialWeightsForExtraLot(string reportDate, string reportTime, string factory, string chemicalId, IEnumerable<int> batchNos)
        {
            var batches = new HashSet<int>(batchNos ?? Enumerable.Empty<int>());
            if (batches.Count == 0 || string.IsNullOrWhiteSpace(chemicalId))
                return false;

            using (var db = OpenConnection())
            {
                db.CreateTable<TempSaveScale>();
                string prefix = string.Join("|", reportDate ?? "", reportTime ?? "", factory ?? "", chemicalId) + "|";
                var candidates = db.Table<TempSaveScale>()
                    .Where(item => item.BatchKey != null && item.BatchKey.StartsWith(prefix))
                    .Select(item => item.BatchKey)
                    .ToList();
                foreach (var key in candidates)
                {
                    var parts = key.Split('|');
                    int parsedBatch;
                    if (parts.Length >= 7
                        && string.Equals(parts[6], "EXTRA:1", StringComparison.OrdinalIgnoreCase)
                        && string.Equals(parts[3], chemicalId, StringComparison.OrdinalIgnoreCase)
                        && int.TryParse(parts[5], out parsedBatch)
                        && batches.Contains(parsedBatch))
                    {
                        return true;
                    }
                }
                return false;
            }
        }

        //AI Edit: Xóa dữ liệu tạm chỉ sau khi batch đã lưu thành công lên SQL Server.
        public void DeletePartialWeights(string batchKey)
        {
            ValidateBatchKey(batchKey);

            using (var db = OpenConnection())
            {
                var items = db.Table<TempSaveScale>()
                    .Where(item => item.BatchKey == batchKey)
                    .ToList();

                db.RunInTransaction(() =>
                {
                    foreach (var item in items)
                    {
                        db.Delete(item);
                    }
                });
            }
        }

        private static void ValidateBatchKey(string batchKey)
        {
            if (string.IsNullOrWhiteSpace(batchKey))
                throw new ArgumentException("BatchKey không được để trống.", nameof(batchKey));
        }

        public async void InsertList(List<TempSaveScale> data)
        {
            await Task.Run(() =>
             {
                 using (var db = OpenConnection())
                 {

                     db.Insert(data);
                 }
             });
            
        }
        public void DeleteOne(TempSaveScale data)
        {
            using (var db = OpenConnection())
            {
                db.Delete(data);
            };
        }
        public List<TempSaveScale> Select()
        {
            using (var db = OpenConnection())
            {
                return db.Table<TempSaveScale>().ToList();
            }
        }

    }
}
