// Adapted from ClickableTransparentOverlay (https://github.com/zaafar/ClickableTransparentOverlay),
// Copyright (c) zaafar, Apache License 2.0. See THIRD-PARTY-NOTICES.md in the repository root.
using Vortice.D3DCompiler;
using Vortice.Direct3D;
using Vortice.Direct3D11;
using Vortice.DXGI;

namespace Laniakea.Attach.Sample;

/// <summary>The fixed DX11 objects ImGui is drawn with: shaders, input layout, blend, raster, depth and sampler states.</summary>
internal sealed class Dx11Pipeline : IDisposable
{
    public const int ConstantBufferSize = 16 * 4;

    private const string VertexShaderCode = """
        cbuffer vertexBuffer : register(b0) { float4x4 ProjectionMatrix; };
        struct VS_INPUT { float2 pos : POSITION; float4 col : COLOR0; float2 uv : TEXCOORD0; };
        struct PS_INPUT { float4 pos : SV_POSITION; float4 col : COLOR0; float2 uv : TEXCOORD0; };
        PS_INPUT main(VS_INPUT input)
        {
            PS_INPUT output;
            output.pos = mul(ProjectionMatrix, float4(input.pos.xy, 0.f, 1.f));
            output.col = input.col;
            output.uv = input.uv;
            return output;
        }
        """;

    private const string PixelShaderCode = """
        struct PS_INPUT { float4 pos : SV_POSITION; float4 col : COLOR0; float2 uv : TEXCOORD0; };
        sampler sampler0;
        Texture2D texture0;
        float4 main(PS_INPUT input) : SV_Target { return input.col * texture0.Sample(sampler0, input.uv); }
        """;

    public Dx11Pipeline(ID3D11Device device)
    {
        using (var vertexBlob = Compile(VertexShaderCode, "vs_4_0"))
        {
            VertexShader = device.CreateVertexShader(vertexBlob);
            InputLayout = device.CreateInputLayout(
            [
                new InputElementDescription("POSITION", 0, Format.R32G32_Float, 0, 0, InputClassification.PerVertexData, 0),
                new InputElementDescription("TEXCOORD", 0, Format.R32G32_Float, 8, 0, InputClassification.PerVertexData, 0),
                new InputElementDescription("COLOR", 0, Format.R8G8B8A8_UNorm, 16, 0, InputClassification.PerVertexData, 0),
            ], vertexBlob);
        }

        using (var pixelBlob = Compile(PixelShaderCode, "ps_4_0"))
            PixelShader = device.CreatePixelShader(pixelBlob);

        ConstantBuffer = device.CreateBuffer(new BufferDescription(ConstantBufferSize, BindFlags.ConstantBuffer, ResourceUsage.Dynamic, CpuAccessFlags.Write));
        Blend = device.CreateBlendState(new BlendDescription(Vortice.Direct3D11.Blend.SourceAlpha, Vortice.Direct3D11.Blend.InverseSourceAlpha,
            Vortice.Direct3D11.Blend.One, Vortice.Direct3D11.Blend.InverseSourceAlpha));
        Rasterizer = device.CreateRasterizerState(new RasterizerDescription(CullMode.None, FillMode.Solid) { ScissorEnable = true });
        Depth = device.CreateDepthStencilState(new DepthStencilDescription(false, DepthWriteMask.All, ComparisonFunction.Always));
        Sampler = device.CreateSamplerState(new SamplerDescription(Filter.MinMagMipLinear, TextureAddressMode.Wrap,
            TextureAddressMode.Wrap, TextureAddressMode.Wrap, 0f, 0, ComparisonFunction.Always, 0f, 0f));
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

    private static Blob Compile(string code, string profile)
    {
        var result = Compiler.Compile(code, "main", "imgui", profile, out var blob, out var errors);
        using (errors)
        {
            if (result.Failure || blob is null)
                throw new InvalidOperationException($"Couldn't compile the {profile} shader: {errors?.AsString()}");
        }

        return blob;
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
