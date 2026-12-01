using Microsoft.Data.Sqlite;
using System.Net.Mail;

var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();
var folder = Path.Combine(app.Environment.ContentRootPath, "Data");
Directory.CreateDirectory(folder);
var connectionString = new SqliteConnectionStringBuilder { DataSource = Path.Combine(folder, "retailnova.db"), ForeignKeys = true, DefaultTimeout = 15 }.ToString();
SqliteConnection Connect() { var c = new SqliteConnection(connectionString); c.Open(); return c; }
using (var c = Connect())
{
    using var t = c.BeginTransaction(deferred: false);
    Exec(c,t,"""
    CREATE TABLE IF NOT EXISTS Products(Id INTEGER PRIMARY KEY AUTOINCREMENT, Name TEXT NOT NULL, Category TEXT NOT NULL, PriceCents INTEGER NOT NULL CHECK(PriceCents>=0), Stock INTEGER NOT NULL CHECK(Stock>=0));
    CREATE TABLE IF NOT EXISTS Clients(Id INTEGER PRIMARY KEY AUTOINCREMENT, Name TEXT NOT NULL, Company TEXT NOT NULL, Email TEXT NOT NULL);
    CREATE TABLE IF NOT EXISTS Orders(Id INTEGER PRIMARY KEY AUTOINCREMENT, ClientId INTEGER NOT NULL REFERENCES Clients(Id), ProductId INTEGER NOT NULL REFERENCES Products(Id), Qty INTEGER NOT NULL CHECK(Qty>0), TotalCents INTEGER NOT NULL CHECK(TotalCents>=0), Status TEXT NOT NULL CHECK(Status IN ('Confirmado','Pendiente')), Date TEXT NOT NULL);
    CREATE TABLE IF NOT EXISTS Metadata(Key TEXT PRIMARY KEY);
    """);
    if (Exec(c,t,"INSERT OR IGNORE INTO Metadata VALUES ('seed-v1')") == 1)
        Exec(c,t,"""
        INSERT INTO Products VALUES (101,'Monitor 24 pulgadas','Informática',17900,24),(102,'Teclado inalámbrico','Accesorios',3900,38),(103,'Ratón ergonómico','Accesorios',2900,12),(104,'Portátil Pro 14','Informática',89900,8),(105,'Base USB-C','Accesorios',7500,17);
        INSERT INTO Clients VALUES (1,'Laura Pérez','Alfa Consulting','laura@ejemplo.test'),(2,'Carlos Martín','Grupo Beta','carlos@ejemplo.test'),(3,'Ana López','Retail Express','ana@ejemplo.test'),(4,'David Ruiz','Servicios Gamma','david@ejemplo.test');
        INSERT INTO Orders VALUES (1001,1,101,2,35800,'Confirmado','2026-11-14'),(1002,2,104,1,89900,'Pendiente','2026-11-14'),(1003,3,105,3,22500,'Confirmado','2026-11-15'),(1004,4,102,4,15600,'Confirmado','2026-11-16');
        """);
    t.Commit();
}
app.UseDefaultFiles();
app.UseStaticFiles();
app.MapGet("/api/data", () => {
    using var c = Connect(); using var t = c.BeginTransaction(deferred:true);
    var products = Read(c,t,"SELECT * FROM Products ORDER BY Id",r=>new {id=r.GetInt64(0),name=r.GetString(1),category=r.GetString(2),price=r.GetInt64(3)/100m,stock=r.GetInt64(4)});
    var clients = Read(c,t,"SELECT * FROM Clients ORDER BY Id",r=>new {id=r.GetInt64(0),name=r.GetString(1),company=r.GetString(2),email=r.GetString(3)});
    var orders = Read(c,t,"SELECT * FROM Orders ORDER BY Id",r=>new {id=r.GetInt64(0),clientId=r.GetInt64(1),productId=r.GetInt64(2),qty=r.GetInt64(3),total=r.GetInt64(4)/100m,status=r.GetString(5),date=r.GetString(6)});
    t.Commit(); return Results.Ok(new {products,clients,orders});
});
IResult Write(Func<SqliteConnection,SqliteTransaction,IResult?> operation) {
    try { using var c=Connect(); using var t=c.BeginTransaction(deferred:false); var error=operation(c,t); if(error is not null) return error; t.Commit(); return Results.Ok(new {message="Operación guardada"}); }
    catch(SqliteException e) when(e.SqliteErrorCode==19) { return Results.Conflict(new {message="Operación incompatible con los datos existentes (por ejemplo, registro vinculado a pedidos)."}); }
    catch(SqliteException e) when(e.SqliteErrorCode==5 || e.SqliteErrorCode==6) { return Results.Conflict(new {message="Base de datos ocupada. Inténtalo de nuevo."}); }
}
IResult? ProductWrite(SqliteConnection c,SqliteTransaction t,long? id,ProductInput p) {
    if(!Valid(p.Name)||!Valid(p.Category)||p.Price<0||p.Price>100000000m||decimal.Round(p.Price,2)!=p.Price||p.Stock<0||p.Stock>1000000) return Bad("Producto no válido; precio con máximo dos decimales y stock entero no negativo.");
    var args=new (string,object)[]{("$n",p.Name!.Trim()),("$c",p.Category!.Trim()),("$p",(long)(p.Price*100)),("$s",p.Stock),("$id",id??0)};
    int n=Exec(c,t,id is null?"INSERT INTO Products(Name,Category,PriceCents,Stock) VALUES ($n,$c,$p,$s)":"UPDATE Products SET Name=$n,Category=$c,PriceCents=$p,Stock=$s WHERE Id=$id",args);
    return n==0?Missing():null;
}
IResult? ClientWrite(SqliteConnection c,SqliteTransaction t,long? id,ClientInput p) {
    if(!Valid(p.Name)||!Valid(p.Company)||!Valid(p.Email)||!MailAddress.TryCreate(p.Email,out var addr)||addr.Address!=p.Email!.Trim()) return Bad("Datos del cliente o correo no válidos.");
    int n=Exec(c,t,id is null?"INSERT INTO Clients(Name,Company,Email) VALUES ($n,$c,$e)":"UPDATE Clients SET Name=$n,Company=$c,Email=$e WHERE Id=$id",("$n",p.Name!.Trim()),("$c",p.Company!.Trim()),("$e",p.Email!.Trim()),("$id",id??0));
    return n==0?Missing():null;
}
app.MapPost("/api/products", (ProductInput p)=>Write((c,t)=>ProductWrite(c,t,null,p)));
app.MapPut("/api/products/{id:long}", (long id,ProductInput p)=>Write((c,t)=>ProductWrite(c,t,id,p)));
app.MapDelete("/api/products/{id:long}", (long id)=>Write((c,t)=>Exec(c,t,"DELETE FROM Products WHERE Id=$id",("$id",id))==0?Missing():null));
app.MapPost("/api/clients", (ClientInput p)=>Write((c,t)=>ClientWrite(c,t,null,p)));
app.MapPut("/api/clients/{id:long}", (long id,ClientInput p)=>Write((c,t)=>ClientWrite(c,t,id,p)));
app.MapDelete("/api/clients/{id:long}", (long id)=>Write((c,t)=>Exec(c,t,"DELETE FROM Clients WHERE Id=$id",("$id",id))==0?Missing():null));
app.MapPost("/api/orders", (OrderInput o)=>Write((c,t)=>{
    if(o.Qty<=0||o.Qty>1000000||o.Status is not ("Confirmado" or "Pendiente")) return Bad("Cantidad o estado no válidos.");
    if(Scalar(c,t,"SELECT Id FROM Clients WHERE Id=$id",("$id",o.ClientId)) is null) return Bad("Cliente inexistente.");
    if(Exec(c,t,"UPDATE Products SET Stock=Stock-$q WHERE Id=$id AND Stock >= $q",("$q",o.Qty),("$id",o.ProductId))==0) return Results.Conflict(new {message="Stock insuficiente o producto inexistente."});
    long price=Convert.ToInt64(Scalar(c,t,"SELECT PriceCents FROM Products WHERE Id=$id",("$id",o.ProductId)));
    Exec(c,t,"INSERT INTO Orders(ClientId,ProductId,Qty,TotalCents,Status,Date) VALUES ($c,$p,$q,$total,$s,$d)",("$c",o.ClientId),("$p",o.ProductId),("$q",o.Qty),("$total",price*o.Qty),("$s",o.Status!),("$d",DateTime.Today.ToString("yyyy-MM-dd")));
    return null;
}));
app.MapPut("/api/orders/{id:long}/status", (long id,StatusInput s)=>Write((c,t)=> s.Status is not ("Confirmado" or "Pendiente")?Bad("Estado no válido."):Exec(c,t,"UPDATE Orders SET Status=$s WHERE Id=$id",("$s",s.Status!),("$id",id))==0?Missing():null));
app.MapDelete("/api/orders/{id:long}", (long id)=>Write((c,t)=>{
    var rows=Read(c,t,"SELECT ProductId,Qty FROM Orders WHERE Id=$id",r=>(ProductId:r.GetInt64(0),Qty:r.GetInt64(1)),("$id",id));
    if(rows.Count==0) return Missing();
    Exec(c,t,"UPDATE Products SET Stock=Stock+$q WHERE Id=$p",("$q",rows[0].Qty),("$p",rows[0].ProductId));
    Exec(c,t,"DELETE FROM Orders WHERE Id=$id",("$id",id)); return null;
}));
app.Run();

static bool Valid(string? s)=>!string.IsNullOrWhiteSpace(s)&&s.Length<=200;
static IResult Bad(string message)=>Results.BadRequest(new {message});
static IResult Missing()=>Results.NotFound(new {message="Registro no encontrado."});
static SqliteCommand Command(SqliteConnection c,SqliteTransaction t,string sql,params (string,object)[] args) { var cmd=c.CreateCommand();cmd.Transaction=t;cmd.CommandText=sql;foreach(var (key,value) in args)cmd.Parameters.AddWithValue(key,value);return cmd; }
static int Exec(SqliteConnection c,SqliteTransaction t,string sql,params (string,object)[] args) {using var cmd=Command(c,t,sql,args);return cmd.ExecuteNonQuery();}
static object? Scalar(SqliteConnection c,SqliteTransaction t,string sql,params (string,object)[] args) {using var cmd=Command(c,t,sql,args);return cmd.ExecuteScalar();}
static List<T> Read<T>(SqliteConnection c,SqliteTransaction t,string sql,Func<SqliteDataReader,T> map,params (string,object)[] args) {using var cmd=Command(c,t,sql,args);using var r=cmd.ExecuteReader();var list=new List<T>();while(r.Read())list.Add(map(r));return list;}
record ProductInput(string? Name,string? Category,decimal Price,int Stock);
record ClientInput(string? Name,string? Company,string? Email);
record OrderInput(long ClientId,long ProductId,int Qty,string? Status);
record StatusInput(string? Status);
