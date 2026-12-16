// 7z 압축 풀기. Windows 내장 tar는 한글 Windows에서 중국어 파일 이름을 풀지 못한다.
// 사용법: dotnet run extract-7z.cs -- <압축 파일> <대상 폴더>
#:package SharpCompress@0.50.12
using SharpCompress.Archives.SevenZip;
using SharpCompress.Common;
using SharpCompress.Readers;

using var archive = SevenZipArchive.OpenArchive(args[0]);
using var reader = archive.ExtractAllEntries();
var options = new ExtractionOptions { ExtractFullPath = true, Overwrite = true };
while (reader.MoveToNextEntry())
{
    if (!reader.Entry.IsDirectory)
    {
        reader.WriteEntryToDirectory(args[1], options);
    }
}