// Copyright 2020 ONIXLabs
//
// Licensed under the Apache License, Version 2.0 (the "License");
// you may not use this file except in compliance with the License.
// You may obtain a copy of the License at
//
//    http://www.apache.org/licenses/LICENSE-2.0
//
// Unless required by applicable law or agreed to in writing, software
// distributed under the License is distributed on an "AS IS" BASIS,
// WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
// See the License for the specific language governing permissions and
// limitations under the License.

using System;
using OnixLabs.Core.Text;

namespace OnixLabs.Core.UnitTests.Text;

public sealed class Base32FormatProviderTests
{
    [Fact(DisplayName = "Base32FormatProvider.Rfc4648 should produce the expected result")]
    public void Base32FormatProviderRfc4648ShouldProduceExpectedAlphabet()
    {
        // Given
        const int expectedValue = 0;
        const string expectedName = "Rfc4648";
        const string expectedAlphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";
        const bool expectedPadding = false;

        // When
        int actualValue = Base32FormatProvider.Rfc4648.Value;
        string actualName = Base32FormatProvider.Rfc4648.Name;
        string actualAlphabet = Base32FormatProvider.Rfc4648.Alphabet;
        bool actualPadding = Base32FormatProvider.Rfc4648.IsPadded;

        // Then
        Assert.Equal(expectedValue, actualValue);
        Assert.Equal(expectedName, actualName);
        Assert.Equal(expectedAlphabet, actualAlphabet);
        Assert.Equal(expectedPadding, actualPadding);
    }

    [Fact(DisplayName = "Base32FormatProvider.ZBase32 should produce the expected result")]
    public void Base32FormatProviderZBase32ShouldProduceExpectedAlphabet()
    {
        // Given
        const int expectedValue = 1;
        const string expectedName = "ZBase32";
        const string expectedAlphabet = "ybndrfg8ejkmcpqxot1uwisza345h769";
        const bool expectedPadding = false;

        // When
        int actualValue = Base32FormatProvider.ZBase32.Value;
        string actualName = Base32FormatProvider.ZBase32.Name;
        string actualAlphabet = Base32FormatProvider.ZBase32.Alphabet;
        bool actualPadding = Base32FormatProvider.ZBase32.IsPadded;

        // Then
        Assert.Equal(expectedValue, actualValue);
        Assert.Equal(expectedName, actualName);
        Assert.Equal(expectedAlphabet, actualAlphabet);
        Assert.Equal(expectedPadding, actualPadding);
    }

    [Fact(DisplayName = "Base32FormatProvider.GeoHash should produce the expected result")]
    public void Base32FormatProviderGeoHashShouldProduceExpectedAlphabet()
    {
        // Given
        const int expectedValue = 2;
        const string expectedName = "GeoHash";
        const string expectedAlphabet = "0123456789bcdefghjkmnpqrstuvwxyz";
        const bool expectedPadding = false;

        // When
        int actualValue = Base32FormatProvider.GeoHash.Value;
        string actualName = Base32FormatProvider.GeoHash.Name;
        string actualAlphabet = Base32FormatProvider.GeoHash.Alphabet;
        bool actualPadding = Base32FormatProvider.GeoHash.IsPadded;

        // Then
        Assert.Equal(expectedValue, actualValue);
        Assert.Equal(expectedName, actualName);
        Assert.Equal(expectedAlphabet, actualAlphabet);
        Assert.Equal(expectedPadding, actualPadding);
    }

    [Fact(DisplayName = "Base32FormatProvider.Crockford should produce the expected result")]
    public void Base32FormatProviderCrockfordShouldProduceExpectedAlphabet()
    {
        // Given
        const int expectedValue = 3;
        const string expectedName = "Crockford";
        const string expectedAlphabet = "0123456789ABCDEFGHJKMNPQRSTVWXYZ";
        const bool expectedPadding = false;

        // When
        int actualValue = Base32FormatProvider.Crockford.Value;
        string actualName = Base32FormatProvider.Crockford.Name;
        string actualAlphabet = Base32FormatProvider.Crockford.Alphabet;
        bool actualPadding = Base32FormatProvider.Crockford.IsPadded;

        // Then
        Assert.Equal(expectedValue, actualValue);
        Assert.Equal(expectedName, actualName);
        Assert.Equal(expectedAlphabet, actualAlphabet);
        Assert.Equal(expectedPadding, actualPadding);
    }

    [Fact(DisplayName = "Base32FormatProvider.ExtendedHex should produce the expected result")]
    public void Base32FormatProviderExtendedHexShouldProduceExpectedAlphabet()
    {
        // Given
        const int expectedValue = 4;
        const string expectedName = "ExtendedHex";
        const string expectedAlphabet = "0123456789ABCDEFGHIJKLMNOPQRSTUV";
        const bool expectedPadding = false;

        // When
        int actualValue = Base32FormatProvider.ExtendedHex.Value;
        string actualName = Base32FormatProvider.ExtendedHex.Name;
        string actualAlphabet = Base32FormatProvider.ExtendedHex.Alphabet;
        bool actualPadding = Base32FormatProvider.ExtendedHex.IsPadded;

        // Then
        Assert.Equal(expectedValue, actualValue);
        Assert.Equal(expectedName, actualName);
        Assert.Equal(expectedAlphabet, actualAlphabet);
        Assert.Equal(expectedPadding, actualPadding);
    }

    [Fact(DisplayName = "Base32FormatProvider.PaddedRfc4648 should produce the expected result")]
    public void Base32FormatProviderPaddedRfc4648ShouldProduceExpectedAlphabet()
    {
        // Given
        const int expectedValue = 5;
        const string expectedName = "PaddedRfc4648";
        const string expectedAlphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";
        const bool expectedPadding = true;

        // When
        int actualValue = Base32FormatProvider.PaddedRfc4648.Value;
        string actualName = Base32FormatProvider.PaddedRfc4648.Name;
        string actualAlphabet = Base32FormatProvider.PaddedRfc4648.Alphabet;
        bool actualPadding = Base32FormatProvider.PaddedRfc4648.IsPadded;

        // Then
        Assert.Equal(expectedValue, actualValue);
        Assert.Equal(expectedName, actualName);
        Assert.Equal(expectedAlphabet, actualAlphabet);
        Assert.Equal(expectedPadding, actualPadding);
    }

    [Fact(DisplayName = "Base32FormatProvider.PaddedZBase32 should produce the expected result")]
    public void Base32FormatProviderPaddedZBase32ShouldProduceExpectedAlphabet()
    {
        // Given
        const int expectedValue = 6;
        const string expectedName = "PaddedZBase32";
        const string expectedAlphabet = "ybndrfg8ejkmcpqxot1uwisza345h769";
        const bool expectedPadding = true;

        // When
        int actualValue = Base32FormatProvider.PaddedZBase32.Value;
        string actualName = Base32FormatProvider.PaddedZBase32.Name;
        string actualAlphabet = Base32FormatProvider.PaddedZBase32.Alphabet;
        bool actualPadding = Base32FormatProvider.PaddedZBase32.IsPadded;

        // Then
        Assert.Equal(expectedValue, actualValue);
        Assert.Equal(expectedName, actualName);
        Assert.Equal(expectedAlphabet, actualAlphabet);
        Assert.Equal(expectedPadding, actualPadding);
    }

    [Fact(DisplayName = "Base32FormatProvider.PaddedGeoHash should produce the expected result")]
    public void Base32FormatProviderPaddedGeoHashShouldProduceExpectedAlphabet()
    {
        // Given
        const int expectedValue = 7;
        const string expectedName = "PaddedGeoHash";
        const string expectedAlphabet = "0123456789bcdefghjkmnpqrstuvwxyz";
        const bool expectedPadding = true;

        // When
        int actualValue = Base32FormatProvider.PaddedGeoHash.Value;
        string actualName = Base32FormatProvider.PaddedGeoHash.Name;
        string actualAlphabet = Base32FormatProvider.PaddedGeoHash.Alphabet;
        bool actualPadding = Base32FormatProvider.PaddedGeoHash.IsPadded;

        // Then
        Assert.Equal(expectedValue, actualValue);
        Assert.Equal(expectedName, actualName);
        Assert.Equal(expectedAlphabet, actualAlphabet);
        Assert.Equal(expectedPadding, actualPadding);
    }

    [Fact(DisplayName = "Base32FormatProvider.PaddedCrockford should produce the expected result")]
    public void Base32FormatProviderPaddedCrockfordShouldProduceExpectedAlphabet()
    {
        // Given
        const int expectedValue = 8;
        const string expectedName = "PaddedCrockford";
        const string expectedAlphabet = "0123456789ABCDEFGHJKMNPQRSTVWXYZ";
        const bool expectedPadding = true;

        // When
        int actualValue = Base32FormatProvider.PaddedCrockford.Value;
        string actualName = Base32FormatProvider.PaddedCrockford.Name;
        string actualAlphabet = Base32FormatProvider.PaddedCrockford.Alphabet;
        bool actualPadding = Base32FormatProvider.PaddedCrockford.IsPadded;

        // Then
        Assert.Equal(expectedValue, actualValue);
        Assert.Equal(expectedName, actualName);
        Assert.Equal(expectedAlphabet, actualAlphabet);
        Assert.Equal(expectedPadding, actualPadding);
    }

    [Fact(DisplayName = "Base32FormatProvider.PaddedExtendedHex should produce the expected result")]
    public void Base32FormatProviderPaddedExtendedHexShouldProduceExpectedAlphabet()
    {
        // Given
        const int expectedValue = 9;
        const string expectedName = "PaddedExtendedHex";
        const string expectedAlphabet = "0123456789ABCDEFGHIJKLMNOPQRSTUV";
        const bool expectedPadding = true;

        // When
        int actualValue = Base32FormatProvider.PaddedExtendedHex.Value;
        string actualName = Base32FormatProvider.PaddedExtendedHex.Name;
        string actualAlphabet = Base32FormatProvider.PaddedExtendedHex.Alphabet;
        bool actualPadding = Base32FormatProvider.PaddedExtendedHex.IsPadded;

        // Then
        Assert.Equal(expectedValue, actualValue);
        Assert.Equal(expectedName, actualName);
        Assert.Equal(expectedAlphabet, actualAlphabet);
        Assert.Equal(expectedPadding, actualPadding);
    }

    [Fact(DisplayName = "Base32FormatProvider.FromName should resolve ExtendedHex and PaddedExtendedHex by their names")]
    public void Base32FormatProviderFromNameShouldResolveExtendedHexByName()
    {
        // When
        Base32FormatProvider unpadded = Base32FormatProvider.FromName("ExtendedHex");
        Base32FormatProvider padded = Base32FormatProvider.FromName("PaddedExtendedHex");

        // Then
        Assert.Same(Base32FormatProvider.ExtendedHex, unpadded);
        Assert.Same(Base32FormatProvider.PaddedExtendedHex, padded);
        Assert.Equal(10, Base32FormatProvider.GetAll().Count);
    }

    [Theory(DisplayName = "Base32FormatProvider.FromName should not resolve the names removed in 17.0.0")]
    [InlineData("Base32Hex")]
    [InlineData("PaddedBase32Hex")]
    public void Base32FormatProviderFromNameShouldNotResolveRemovedNames(string name)
    {
        // When
        Exception exception = Assert.Throws<ArgumentException>(() => Base32FormatProvider.FromName(name));

        // Then
        Assert.Contains(name, exception.Message);
    }

    [Fact(DisplayName = "Base32FormatProvider.GetFormat should return Base32FormatProvider when the given type is Base32FormatProvider")]
    public void Base32FormatProviderShouldReturnBase32FormatProviderWhenGivenTypeIsBase32FormatProvider()
    {
        // Given
        Type type = typeof(Base32FormatProvider);

        // When
        object? result = Base32FormatProvider.Rfc4648.GetFormat(type);

        // Then
        Assert.NotNull(result);
        Assert.IsType<Base32FormatProvider>(result);
    }

    [Fact(DisplayName = "Base32FormatProvider.GetFormat should return null when the given type is not Base32FormatProvider")]
    public void Base32FormatProviderShouldReturnNullWhenGivenTypeIsNotBase32FormatProvider()
    {
        // Given
        Type type = typeof(object);

        // When
        object? result = Base32FormatProvider.Rfc4648.GetFormat(type);

        // Then
        Assert.Null(result);
    }
}
