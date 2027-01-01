using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace MerrillConverter.DrawingTool;

/// <summary>
/// Parser of the SVG path data that <c>assets/logo.svg</c> uses: the absolute
/// commands M (move to), L (line to), C (cubic Bézier curve) and Z/z (close
/// path), with the implicit repetition of coordinates that the SVG grammar
/// allows. Any other command, among them every relative command, is rejected.
/// </summary>
internal static class PathData
{
    /// <summary>Parses path data; every point is moved by the offset (the translation of the path).</summary>
    public static PathGeometry Parse(string data, Vector offset)
    {
        List<object> tokens = Tokenize(data);
        var geometry = new PathGeometry { FillRule = FillRule.Nonzero };
        PathFigure? figure = null;
        Point subpathStart = default;
        bool closed = false;
        char command = '\0';
        int index = 0;

        while (index < tokens.Count)
        {
            if (tokens[index] is char letter)
            {
                command = letter;
                index++;
            }
            else if (command is '\0' or 'Z' or 'z')
            {
                throw new ToolException($"Path data: a number without a command at token {index + 1}.");
            }

            switch (command)
            {
                case 'M':
                    figure = new PathFigure { StartPoint = ReadPoint(tokens, ref index) + offset, IsFilled = true };
                    geometry.Figures.Add(figure);
                    subpathStart = figure.StartPoint;
                    closed = false;
                    command = 'L'; // Further coordinate pairs after M are implicit L commands.
                    break;
                case 'L':
                    figure = ContinueFigure(geometry, figure, subpathStart, ref closed);
                    figure.Segments.Add(new LineSegment(ReadPoint(tokens, ref index) + offset, true));
                    break;
                case 'C':
                    figure = ContinueFigure(geometry, figure, subpathStart, ref closed);
                    Point control1 = ReadPoint(tokens, ref index) + offset;
                    Point control2 = ReadPoint(tokens, ref index) + offset;
                    figure.Segments.Add(new BezierSegment(control1, control2, ReadPoint(tokens, ref index) + offset, true));
                    break;
                case 'Z':
                case 'z':
                    if (figure is null || closed)
                    {
                        throw new ToolException("Path data: close path without an open subpath.");
                    }

                    figure.IsClosed = true;
                    closed = true;
                    break;
                default:
                    throw new ToolException($"Path data: the command '{command}' is not supported (supported: absolute M, L, C, Z).");
            }
        }

        if (geometry.Figures.Count == 0)
        {
            throw new ToolException("Path data: empty path.");
        }

        return geometry;
    }

    /// <summary>
    /// Returns the figure that a drawing command continues. After a close path
    /// a new subpath begins at the start point of the closed one (SVG rule).
    /// </summary>
    private static PathFigure ContinueFigure(PathGeometry geometry, PathFigure? figure, Point subpathStart, ref bool closed)
    {
        if (figure is null)
        {
            throw new ToolException("Path data: a drawing command before the first M.");
        }

        if (!closed)
        {
            return figure;
        }

        closed = false;
        var next = new PathFigure { StartPoint = subpathStart, IsFilled = true };
        geometry.Figures.Add(next);
        return next;
    }

    private static Point ReadPoint(List<object> tokens, ref int index)
    {
        if (index + 1 >= tokens.Count || tokens[index] is not double x || tokens[index + 1] is not double y)
        {
            throw new ToolException($"Path data: expected a coordinate pair at token {index + 1}.");
        }

        index += 2;
        return new Point(x, y);
    }

    /// <summary>Splits path data into command letters (char) and numbers (double).</summary>
    private static List<object> Tokenize(string data)
    {
        var tokens = new List<object>();
        int position = 0;
        while (position < data.Length)
        {
            char c = data[position];
            if (char.IsWhiteSpace(c) || c == ',')
            {
                position++;
            }
            else if (char.IsAsciiLetter(c) && c is not ('e' or 'E'))
            {
                tokens.Add(c);
                position++;
            }
            else
            {
                int start = position;
                if (c is '+' or '-')
                {
                    position++;
                }

                while (position < data.Length && (char.IsAsciiDigit(data[position]) || data[position] == '.'))
                {
                    position++;
                }

                if (position < data.Length && data[position] is 'e' or 'E')
                {
                    position++;
                    if (position < data.Length && data[position] is '+' or '-')
                    {
                        position++;
                    }

                    while (position < data.Length && char.IsAsciiDigit(data[position]))
                    {
                        position++;
                    }
                }

                string text = data[start..position];
                if (!double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double value) || !double.IsFinite(value))
                {
                    throw new ToolException($"Path data: cannot read \"{(text.Length > 0 ? text : c.ToString())}\" at position {start}.");
                }

                tokens.Add(value);
            }
        }

        return tokens;
    }
}
