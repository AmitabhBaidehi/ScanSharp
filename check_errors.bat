dotnet build "E:\Backup\ScanSharp\ScanSharp.sln" > errors.txt 2>&1
findstr /i "error" errors.txt
