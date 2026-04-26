' NX journal: measures solid volume and axis-aligned bounding box per part.
' Invoked by ShelfVolume.exe via run_journal.exe with SHELF_JOB_FILE pointing to a text job file:
'   OUT=<absolute path to output csv>
'   PART=<absolute path to .prt>
' Output CSV columns:
'   PartPath,PartNumber,SolidVolumeMm3,ShelfBoundingVolumeMm3,Lx,Ly,Lz,Status,Detail
Option Strict Off
Imports System
Imports System.Collections.Generic
Imports System.Globalization
Imports System.IO
Imports NXOpen
Imports NXOpen.UF

Public Module ShelfMeasure
    Public Sub Main()
        Dim jobFile = Environment.GetEnvironmentVariable("SHELF_JOB_FILE")
        If String.IsNullOrEmpty(jobFile) OrElse Not File.Exists(jobFile) Then
            Throw New InvalidOperationException("Environment variable SHELF_JOB_FILE must point to a job file.")
        End If

        Dim outPath As String = Nothing
        Dim parts As New List(Of String)
        For Each raw In File.ReadAllLines(jobFile)
            Dim line = raw.Trim()
            If line.Length = 0 Then Continue For
            If line.StartsWith("OUT=", StringComparison.OrdinalIgnoreCase) Then
                outPath = line.Substring(4).Trim()
            ElseIf line.StartsWith("PART=", StringComparison.OrdinalIgnoreCase) Then
                parts.Add(line.Substring(5).Trim())
            End If
        Next

        If String.IsNullOrEmpty(outPath) Then Throw New InvalidOperationException("Job file must contain OUT= line.")

        Dim theSession = Session.GetSession()
        Dim ufs = UFSession.GetUFSession()
        Dim lw = theSession.ListingWindow
        lw.Open()

        Using sw As New StreamWriter(outPath)
            sw.WriteLine("PartPath,PartNumber,SolidVolumeMm3,ShelfBoundingVolumeMm3,Lx,Ly,Lz,Status,Detail")
            For Each partPath In parts
                sw.WriteLine(MeasureOneLine(theSession, ufs, partPath))
            Next
        End Using

        lw.WriteLine("ShelfMeasure: wrote " & outPath)
        lw.Flush()
    End Sub

    Private Function MeasureOneLine(theSession As Session, ufs As UFSession, partPath As String) As String
        Dim partNumber = ""
        Dim solid As String = ""
        Dim boxVol As String = ""
        Dim lxS As String = ""
        Dim lyS As String = ""
        Dim lzS As String = ""
        Dim status = "Ok"
        Dim detail = ""

        Try
            If Not File.Exists(partPath) Then
                status = "MissingFile"
                detail = "File not found"
                Return CsvLine(partPath, partNumber, solid, boxVol, lxS, lyS, lzS, status, detail)
            End If

            Dim loadStatus As PartLoadStatus = Nothing
            Dim part As Part = theSession.Parts.Open(partPath, loadStatus)

            Dim bodies As New List(Of Body)
            For Each b As Body In part.Bodies
                If b.IsSolidBody Then bodies.Add(b)
            Next

            If bodies.Count = 0 Then
                TryClosePart(part)
                status = "NoSolid"
                detail = "No solid bodies"
                Return CsvLine(partPath, partNumber, solid, boxVol, lxS, lyS, lzS, status, detail)
            End If

            Dim bbox(5) As Double
            Dim minX As Double = 0, minY As Double = 0, minZ As Double = 0
            Dim maxX As Double = 0, maxY As Double = 0, maxZ As Double = 0
            Dim first As Boolean = True
            For Each b In bodies
                ufs.Modl.AskBoundingBox(b.Tag, bbox)
                If first Then
                    minX = bbox(0) : minY = bbox(1) : minZ = bbox(2)
                    maxX = bbox(3) : maxY = bbox(4) : maxZ = bbox(5)
                    first = False
                Else
                    minX = Math.Min(minX, bbox(0))
                    minY = Math.Min(minY, bbox(1))
                    minZ = Math.Min(minZ, bbox(2))
                    maxX = Math.Max(maxX, bbox(3))
                    maxY = Math.Max(maxY, bbox(4))
                    maxZ = Math.Max(maxZ, bbox(5))
                End If
            Next

            Dim lx = maxX - minX
            Dim ly = maxY - minY
            Dim lz = maxZ - minZ
            lxS = Fmt(lx) : lyS = Fmt(ly) : lzS = Fmt(lz)
            boxVol = Fmt(lx * ly * lz)

            Dim unitObj = part.UnitCollection.FindObject(UFConstants.UF_UNIT_VOLUME_mm3)
            Dim units(0) As Unit
            units(0) = CType(unitObj, Unit)
            Dim collector = part.ScRuleFactory.CreateRuleBodyDumb(bodies.ToArray(), True)
            Dim mb = part.MeasureManager.NewMassProperties(units, 0.99, True, collector)
            solid = Fmt(mb.Volume)
            mb.Dispose()
            collector.Dispose()

            TryClosePart(part)
        Catch ex As Exception
            status = "Error"
            detail = ex.Message
        End Try

        Return CsvLine(partPath, partNumber, solid, boxVol, lxS, lyS, lzS, status, detail)
    End Function

    Private Sub TryClosePart(part As Part)
        Try
            part.Close(BasePart.CloseWholeTree.True, BasePart.CloseModified.CloseModified, Nothing)
        Catch
        End Try
    End Sub

    Private Function Fmt(v As Double) As String
        Return v.ToString("0.###", CultureInfo.InvariantCulture)
    End Function

    Private Function CsvLine(partPath As String, partNumber As String,
                              solid As String, boxVol As String,
                              lx As String, ly As String, lz As String,
                              status As String, detail As String) As String
        Return String.Join(",", New String() {
            Q(partPath), Q(partNumber), Q(solid), Q(boxVol), Q(lx), Q(ly), Q(lz), Q(status), Q(detail)
        })
    End Function

    Private Function Q(s As String) As String
        If s Is Nothing Then s = ""
        If s.IndexOfAny(New Char() {","c, """"c, ControlChars.Cr, ControlChars.Lf}) >= 0 Then
            Return """" & s.Replace("""", """""") & """"
        End If
        Return s
    End Function
End Module
