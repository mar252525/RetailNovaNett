# RetailNova.NET — aplicación educativa

Requisitos: Windows 11, SDK .NET 8, PowerShell, navegador, Internet durante la primera restauración NuGet. No requiere instalar un servidor SQLite. Visual Studio 2022 versión 17.8 o posterior (preferiblemente actualizado).

## Inicio con Visual Studio 2022
1. En Visual Studio Installer, instala la carga de trabajo Desarrollo de ASP.NET y web y el SDK de .NET 8.
2. Extrae todo el ZIP y abre RetailNova.sln.
3. Restaura los paquetes NuGet (clic derecho en la solución).
4. Compila con Ctrl+Mayús+B.
5. Selecciona el perfil RetailNova y pulsa F5. Se abrirá http://localhost:5080.

La adaptación se ha revisado estáticamente; no se ha compilado porque el entorno no dispone del SDK .NET.

## Inicio por terminal
1. Descomprime el ZIP y abre PowerShell en la carpeta RetailNovaNet (donde está RetailNova.csproj).
2. `dotnet --version`
3. `dotnet restore`
4. `dotnet build --no-restore`
5. `dotnet run --no-build --urls http://localhost:5080`
6. Abre http://localhost:5080 en el navegador. Mantén abierta la terminal. Ctrl+C para detener.

La base de datos Data/retailnova.db se crea automáticamente y solo se cargan los datos ficticios la primera vez. No abras index.html directamente: necesita el servidor.

## Archivos
- RetailNova.csproj: configuración y dependencia Microsoft.Data.Sqlite 8.0.20.
- Program.cs: API REST, validaciones, transacciones, consultas SQL parametrizadas, creación de tablas.
- wwwroot/index.html: interfaz original adaptada.
- wwwroot/styles.css: diseño original.
- wwwroot/app.js: interacción, solicitudes HTTP y exportación CSV.
- Data/retailnova.db: base de datos creada en el primer arranque.

## Prueba en clase
1. Comprueba 5 productos, 4 clientes, 4 pedidos y 739 EUR en ventas confirmadas.
2. Crea un cliente y un pedido de 5 monitores (179 EUR cada uno): 895 EUR. El stock pasa de 24 a 19. Si es confirmado, ventas 1634 EUR.
3. Intenta pedir 20 monitores: el servidor rechaza la operación.
4. Abre otra pestaña, actualiza y observa los datos compartidos. La interfaz refresca automáticamente cada 10 segundos fuera de formularios.
5. Elimina el pedido recién creado: stock 24. Intenta eliminar un producto con pedidos: debe rechazarse.
6. Detén y reinicia el servidor: los datos persisten.
7. Exporta los pedidos a CSV.

## Copia y reinicio
Detén el servidor antes de copiar la base de datos. Para reiniciar la demo, con el servidor detenido, renombra la carpeta Data (conserva una copia) y arranca otra vez.

## Alcance
Aplicación web local para clase, sin autenticación ni permisos. No exponer a Internet. Cada pedido corresponde a un producto; pendiente reserva stock y no cuenta como venta. La edición directa de stock se trata como ajuste manual; no existe auditoría. No se importan datos LocalStorage de la demo anterior. Se utiliza SQL directo (ADO.NET) para reducir dependencias y facilitar el aprendizaje. Los precios se guardan en céntimos enteros. No se ha podido compilar ni ejecutar ASP.NET Core en el entorno de creación por falta de SDK; se verificó sintaxis JavaScript y el esquema, datos iniciales, actualización condicional de stock y claves foráneas con SQLite.
