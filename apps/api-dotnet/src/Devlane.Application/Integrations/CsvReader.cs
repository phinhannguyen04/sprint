using System.Text;

namespace Devlane.Application.Integrations;

/// <summary>RFC 4180 reader matching Go encoding/csv defaults used by the importer (TrimLeadingSpace, ragged rows allowed, empty lines skipped).</summary>
public static class CsvReader
{
    /// <summary>Phân tích nội dung CSV thành danh sách dòng và ô.</summary>
    public static List<List<string>> Parse(string text)
    {
        var rows = new List<List<string>>();
        var i = 0;
        var n = text.Length;
        var line = 1;
        if (n > 0 && text[0] == '﻿')
        {
            i = 1;
        }
        while (i < n)
        {
            // skip blank lines
            if (text[i] == '\r' || text[i] == '\n')
            {
                if (text[i] == '\n')
                {
                    line++;
                }
                i++;
                continue;
            }
            var row = new List<string>();
            while (true)
            {
                while (i < n && (text[i] == ' ' || text[i] == '\t'))
                {
                    i++; // TrimLeadingSpace
                }
                var sb = new StringBuilder();
                if (i < n && text[i] == '"')
                {
                    var startLine = line;
                    i++;
                    var closed = false;
                    while (i < n)
                    {
                        if (text[i] == '"')
                        {
                            if (i + 1 < n && text[i + 1] == '"')
                            {
                                sb.Append('"');
                                i += 2;
                                continue;
                            }
                            i++;
                            closed = true;
                            break;
                        }
                        if (text[i] == '\n')
                        {
                            line++;
                        }
                        sb.Append(text[i++]);
                    }
                    if (!closed)
                    {
                        throw new FormatException($"record on line {startLine}; parse error on line {line}, column 0: extraneous or missing \" in quoted-field");
                    }
                    if (i < n && text[i] != ',' && text[i] != '\r' && text[i] != '\n')
                    {
                        throw new FormatException($"parse error on line {line}, column {i}: extraneous or missing \" in quoted-field");
                    }
                }
                else
                {
                    while (i < n && text[i] != ',' && text[i] != '\r' && text[i] != '\n')
                    {
                        if (text[i] == '"')
                        {
                            throw new FormatException($"parse error on line {line}, column {i}: bare \" in non-quoted field");
                        }
                        sb.Append(text[i++]);
                    }
                }
                row.Add(sb.ToString());
                if (i < n && text[i] == ',')
                {
                    i++;
                    continue;
                }
                break;
            }
            if (i < n && text[i] == '\r')
            {
                i++;
            }
            if (i < n && text[i] == '\n')
            {
                i++;
                line++;
            }
            rows.Add(row);
        }
        return rows;
    }
}
