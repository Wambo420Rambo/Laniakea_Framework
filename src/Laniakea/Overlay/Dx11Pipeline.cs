// Adapted from ClickableTransparentOverlay (https://github.com/zaafar/ClickableTransparentOverlay),
// Copyright (c) zaafar, Apache License 2.0. See THIRD-PARTY-NOTICES.md.
using Vortice.Direct3D;
using Vortice.Direct3D11;
using Vortice.DXGI;

namespace Laniakea.Overlay;

/// <summary>The fixed DX11 objects ImGui is drawn with: shaders, input layout, blend, raster, depth and sampler states.</summary>
internal sealed class Dx11Pipeline : IDisposable
{
    public const int ConstantBufferSize = 16 * 4;

    public Dx11Pipeline(ID3D11Device device)
    {
        // Bytecode compiled ahead of time (Dx11Shaders): no d3dcompiler_47.dll at run time, no compile at startup.
        using var construction = new DeviceConstruction();
        var vertexCode = Dx11Shaders.VertexBytecode;
        VertexShader = construction.Own(device.CreateVertexShader(vertexCode));
        InputLayout = construction.Own(device.CreateInputLayout(
        [
            new InputElementDescription("POSITION", 0, Format.R32G32_Float, 0, 0, InputClassification.PerVertexData, 0),
            new InputElementDescription("TEXCOORD", 0, Format.R32G32_Float, 8, 0, InputClassification.PerVertexData, 0),
            new InputElementDescription("COLOR", 0, Format.R8G8B8A8_UNorm, 16, 0, InputClassification.PerVertexData, 0),
        ], vertexCode));

        PixelShader = construction.Own(device.CreatePixelShader(Dx11Shaders.PixelBytecode));

        ConstantBuffer = construction.Own(device.CreateBuffer(new BufferDescription(ConstantBufferSize, BindFlags.ConstantBuffer, ResourceUsage.Dynamic, CpuAccessFlags.Write)));
        Blend = construction.Own(device.CreateBlendState(new BlendDescription(Vortice.Direct3D11.Blend.SourceAlpha, Vortice.Direct3D11.Blend.InverseSourceAlpha,
            Vortice.Direct3D11.Blend.One, Vortice.Direct3D11.Blend.InverseSourceAlpha)));
        Rasterizer = construction.Own(device.CreateRasterizerState(new RasterizerDescription(CullMode.None, FillMode.Solid) { ScissorEnable = true }));
        Depth = construction.Own(device.CreateDepthStencilState(new DepthStencilDescription(false, DepthWriteMask.All, ComparisonFunction.Always)));
        Sampler = construction.Own(device.CreateSamplerState(new SamplerDescription(Filter.MinMagMipLinear, TextureAddressMode.Wrap,
            TextureAddressMode.Wrap, TextureAddressMode.Wrap, 0f, 0, ComparisonFunction.Always, 0f, 0f)));
        construction.Complete();
    }

    public ID3D11VertexShader VertexShader { get; }
    public ID3D11PixelShader PixelShader { get; }
    public ID3D11InputLayout InputLayout { get; }
    public ID3D11Buffer ConstantBuffer { get; }
    public ID3D11BlendState Blend { get; }
    public ID3D11RasterizerState Rasterizer { get; }
    public ID3D11DepthStencilState Depth { get; }
    public ID3D11SamplerState Sampler { get; }

    /// <summary>Sets every fixed state on <paramref name="context"/> (buffers and viewport are set by the renderer).</summary>
    public void Apply(ID3D11DeviceContext context)
    {
        context.IASetInputLayout(InputLayout);
        context.IASetPrimitiveTopology(PrimitiveTopology.TriangleList);
        context.VSSetShader(VertexShader);
        context.VSSetConstantBuffer(0, ConstantBuffer);
        context.PSSetShader(PixelShader);
        context.PSSetSampler(0, Sampler);
        context.GSSetShader(null);
        context.HSSetShader(null);
        context.DSSetShader(null);
        context.CSSetShader(null);
        context.OMSetBlendState(Blend, new Vortice.Mathematics.Color4(0f, 0f, 0f, 0f));
        context.OMSetDepthStencilState(Depth);
        context.RSSetState(Rasterizer);
    }

    public void Dispose()
    {
        Sampler.Dispose();
        Depth.Dispose();
        Rasterizer.Dispose();
        Blend.Dispose();
        ConstantBuffer.Dispose();
        PixelShader.Dispose();
        InputLayout.Dispose();
        VertexShader.Dispose();
    }
}
