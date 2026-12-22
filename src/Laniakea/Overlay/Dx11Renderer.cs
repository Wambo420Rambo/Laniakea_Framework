// Adapted from ClickableTransparentOverlay (https://github.com/zaafar/ClickableTransparentOverlay),
// Copyright (c) zaafar, Apache License 2.0. See THIRD-PARTY-NOTICES.md.
using ImGuiNET;
using Vortice.Direct3D11;
using Vortice.DXGI;
using Vortice.Mathematics;

namespace Laniakea.Overlay;

/// <summary>
/// Draws ImGui's draw data with DX11 and owns the textures ImGui draws with.
/// Pictures are uploaded straight from RGBA bytes; nothing else reads them.
/// </summary>
internal sealed unsafe class Dx11Renderer : IDisposable
{
    private readonly ID3D11Device _device;
    private readonly ID3D11DeviceContext _context;
    private readonly Dx11Pipeline _pipeline;
    private readonly Dictionary<IntPtr, ID3D11ShaderResourceView> _textures = [];
    private ID3D11Buffer? _vertices, _indices;
    private int _vertexCapacity, _indexCapacity;

    public Dx11Renderer(ID3D11Device device, ID3D11DeviceContext context)
    {
        _device = device;
        _context = context;
        _pipeline = new Dx11Pipeline(device);
    }

    /// <summary>Uploads <paramref name="width"/> × <paramref name="height"/> RGBA pixels. Returns the ImGui texture id.</summary>
    public IntPtr CreateTexture(ReadOnlySpan<byte> rgba, int width, int height)
    {
        if (!HasCompletePixels(rgba.Length, width, height))
            throw new ArgumentException("The picture's size doesn't match its pixels.", nameof(rgba));
        fixed (byte* pixels = rgba)
            return Upload(pixels, width, height);
    }

    // Validate before pinning the byte span and handing it to native DX11.
    // Multiplying three ints can overflow and mistakenly accept an empty span.
    internal static bool HasCompletePixels(int bytes, int width, int height) =>
        width > 0 && height > 0 && (long)width * height <= bytes / 4;

    public void DestroyTexture(IntPtr texture)
    {
        if (_textures.Remove(texture, out var view)) view.Dispose();
    }

    /// <summary>Builds ImGui's font atlas and uploads it, replacing the old one.</summary>
    public void UploadFonts()
    {
        var fonts = ImGui.GetIO().Fonts;
        DestroyTexture(fonts.TexID);
        fonts.GetTexDataAsRGBA32(out byte* pixels, out var width, out var height);
        fonts.SetTexID(Upload(pixels, width, height));
        fonts.ClearTexData();
    }

    private IntPtr Upload(byte* pixels, int width, int height)
    {
        var description = new Texture2DDescription(Format.R8G8B8A8_UNorm, width, height, 1, 1);
        using var texture = _device.CreateTexture2D(description, [new SubresourceData((IntPtr)pixels, width * 4)]);
        var view = _device.CreateShaderResourceView(texture,
            new ShaderResourceViewDescription(texture, Vortice.Direct3D.ShaderResourceViewDimension.Texture2D, Format.R8G8B8A8_UNorm, 0, 1));
        _textures[view.NativePointer] = view;
        return view.NativePointer;
    }

    /// <summary>Draws this frame's ImGui draw data onto the bound render target.</summary>
    public void Render(ImDrawDataPtr data, ID3D11RenderTargetView? output)
    {
        if (data.DisplaySize.X <= 0f || data.DisplaySize.Y <= 0f || data.TotalVtxCount == 0) return;
        EnsureBuffers(data.TotalVtxCount, data.TotalIdxCount);
        Upload(data);
        WriteProjection(data);
        SetupRenderState(data, output);

        var clip = data.DisplayPos;
        var indexOffset = 0;
        var vertexOffset = 0;
        IntPtr bound = IntPtr.Zero;
        for (var list = 0; list < data.CmdListsCount; list++)
        {
            var commands = data.CmdLists[list];
            for (var i = 0; i < commands.CmdBuffer.Size; i++)
            {
                var command = commands.CmdBuffer[i];
                if (command.UserCallback != IntPtr.Zero)
                {
                    // ImGui's own "reset the render state" marker, or a callback a developer added with
                    // ImDrawList.AddCallback: it runs here, in order, and may change any state.
                    if (command.UserCallback == ResetRenderStateCallback) SetupRenderState(data, output);
                    else ((delegate* unmanaged[Cdecl]<ImDrawList*, ImDrawCmd*, void>)command.UserCallback)(
                        commands.NativePtr, (ImDrawCmd*)commands.CmdBuffer.Data + i);
                    bound = IntPtr.Zero; // the callback may have bound another texture
                    continue;
                }

                if (command.ElemCount == 0) continue;
                var rect = command.ClipRect;
                if (rect.Z <= rect.X || rect.W <= rect.Y) continue;
                _context.RSSetScissorRect((int)(rect.X - clip.X), (int)(rect.Y - clip.Y), (int)(rect.Z - rect.X), (int)(rect.W - rect.Y));

                var id = command.GetTexID();
                var selection = TextureBinding.Select(_textures, id, bound, out var view);
                if (selection == TextureSelection.Skip) continue;
                if (selection == TextureSelection.Bind)
                {
                    _context.PSSetShaderResource(0, view!);
                    bound = id;
                }

                _context.DrawIndexed((int)command.ElemCount, (int)command.IdxOffset + indexOffset, (int)command.VtxOffset + vertexOffset);
            }

            indexOffset += commands.IdxBuffer.Size;
            vertexOffset += commands.VtxBuffer.Size;
        }
    }

    /// <summary>ImGui's <c>ImDrawCallback_ResetRenderState</c>: not a function, a marker that asks for the state below again.</summary>
    internal static readonly IntPtr ResetRenderStateCallback = -8;

    // Viewport, buffers, shaders, blend, rasterizer and sampler: what every ImGui draw expects.
    private void SetupRenderState(ImDrawDataPtr data, ID3D11RenderTargetView? output)
    {
        // A draw callback may rebind or unbind the output merger before the reset marker.
        if (output is not null) _context.OMSetRenderTargets(output);
        _context.RSSetViewport(new Viewport(0f, 0f, data.DisplaySize.X, data.DisplaySize.Y, 0f, 1f));
        _context.IASetVertexBuffer(0, _vertices!, sizeof(ImDrawVert));
        _context.IASetIndexBuffer(_indices, Format.R16_UInt, 0);
        _pipeline.Apply(_context);
    }

    private void EnsureBuffers(int vertices, int indices)
    {
        if (_vertices is null || _vertexCapacity < vertices)
        {
            _vertices?.Dispose();
            _vertexCapacity = vertices + 5000;
            _vertices = _device.CreateBuffer(new BufferDescription(_vertexCapacity * sizeof(ImDrawVert),
                BindFlags.VertexBuffer, ResourceUsage.Dynamic, CpuAccessFlags.Write));
        }

        if (_indices is null || _indexCapacity < indices)
        {
            _indices?.Dispose();
            _indexCapacity = indices + 10000;
            _indices = _device.CreateBuffer(new BufferDescription(_indexCapacity * sizeof(ushort),
                BindFlags.IndexBuffer, ResourceUsage.Dynamic, CpuAccessFlags.Write));
        }
    }

    private void Upload(ImDrawDataPtr data)
    {
        using var vertexMap = MapWrite(_vertices!);
        using var indexMap = MapWrite(_indices!);
        var vertex = (ImDrawVert*)vertexMap.Data.DataPointer;
        var index = (ushort*)indexMap.Data.DataPointer;
        for (var list = 0; list < data.CmdListsCount; list++)
        {
            var commands = data.CmdLists[list];
            var vertexBytes = commands.VtxBuffer.Size * sizeof(ImDrawVert);
            Buffer.MemoryCopy((void*)commands.VtxBuffer.Data, vertex, vertexBytes, vertexBytes);
            var indexBytes = commands.IdxBuffer.Size * sizeof(ushort);
            Buffer.MemoryCopy((void*)commands.IdxBuffer.Data, index, indexBytes, indexBytes);
            vertex += commands.VtxBuffer.Size;
            index += commands.IdxBuffer.Size;
        }
    }

    private GraphicsMap<(ID3D11DeviceContext Context, ID3D11Buffer Buffer), MappedSubresource> MapWrite(ID3D11Buffer buffer) =>
        new((_context, buffer), static state => state.Context.Map(state.Buffer, 0, MapMode.WriteDiscard),
            static state => state.Context.Unmap(state.Buffer, 0));

    private void WriteProjection(ImDrawDataPtr data)
    {
        float l = data.DisplayPos.X, r = l + data.DisplaySize.X;
        float t = data.DisplayPos.Y, b = t + data.DisplaySize.Y;
        using var map = MapWrite(_pipeline.ConstantBuffer);
        var m = (float*)map.Data.DataPointer;
        m[0] = 2f / (r - l); m[1] = 0f; m[2] = 0f; m[3] = 0f;
        m[4] = 0f; m[5] = 2f / (t - b); m[6] = 0f; m[7] = 0f;
        m[8] = 0f; m[9] = 0f; m[10] = 0.5f; m[11] = 0f;
        m[12] = (r + l) / (l - r); m[13] = (t + b) / (b - t); m[14] = 0.5f; m[15] = 1f;
    }

    public void Dispose()
    {
        foreach (var view in _textures.Values) view.Dispose();
        _textures.Clear();
        _vertices?.Dispose();
        _indices?.Dispose();
        _pipeline.Dispose();
    }
}
