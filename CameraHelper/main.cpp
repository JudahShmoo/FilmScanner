#include "camera_helper.h"

#include <iostream>
#include <algorithm>
#include <memory>
#include <cstring>
#include <fstream>
#include <vector>
#include <mutex>
#include <condition_variable>
#include <chrono>
#include <cstdint>
#include <string>
#include <sys/mman.h>
#include <libcamera/libcamera.h>

class CameraSession {
public:
	CameraSession() : cm_(std::make_unique<libcamera::CameraManager>()) {
		dngSettings_.black_level[0] = 0;
		dngSettings_.black_level[1] = 0;
		dngSettings_.black_level[2] = 0;
		dngSettings_.black_level[3] = 0;
		dngSettings_.white_level = 4095;
		dngSettings_.as_shot_neutral[0] = 1;
		dngSettings_.as_shot_neutral[1] = 1;
		dngSettings_.as_shot_neutral[2] = 1;
		for (int i = 0; i < 9; ++i) {
			dngSettings_.color_matrix_numerators[i] = (i % 4 == 0) ? 1 : 0;
			dngSettings_.color_matrix_denominators[i] = 1;
		}
	}

	~CameraSession() {
		close();
	}

	bool initialize() {
		int ret = cm_->start();
		if (ret) {
			std::cerr << "Failed to start camera manager: " << std::strerror(-ret) << std::endl;
			return false;
		}
		return true;
	}

	bool setDngSettings(const CameraDngSettings& settings) {
		if (settings.white_level == 0) {
			std::cerr << "DNG white level must be greater than zero." << std::endl;
			return false;
		}
		for (int i = 0; i < 9; ++i) {
			if (settings.color_matrix_denominators[i] == 0) {
				std::cerr << "DNG color matrix denominators must be nonzero." << std::endl;
				return false;
			}
		}
		dngSettings_ = settings;
		return true;
	}

	bool open() {
		auto rawCameras = cm_->cameras();
		if (rawCameras.empty()) {
			std::cerr << "No cameras found." << std::endl;
			return false;
		}

		camera_ = rawCameras[0];
		if (camera_->acquire()) {
			std::cerr << "Failed to acquire camera." << std::endl;
			return false;
		}

		auto config = camera_->generateConfiguration({ libcamera::StreamRole::Raw });
		if (!config || config->empty()) {
			std::cerr << "Failed to generate configuration." << std::endl;
			camera_->release();
			return false;
		}

		config->validate();
		if (camera_->configure(config.get()) < 0) {
			std::cerr << "Failed to configure camera." << std::endl;
			camera_->release();
			return false;
		}

		const auto& streamConfig = config->at(0);
		pixelFormat_ = streamConfig.pixelFormat.toString();
		width_ = streamConfig.size.width;
		height_ = streamConfig.size.height;
		stride_ = streamConfig.stride;

		std::cout << "Raw stream format: " << pixelFormat_ << std::endl;
		std::cout << "Raw stream size: " << streamConfig.size.toString() << std::endl;
		std::cout << "Raw stream stride: " << stride_ << std::endl;

		allocator_ = std::make_unique<libcamera::FrameBufferAllocator>(camera_);
		stream_ = config->at(0).stream();
		if (allocator_->allocate(stream_) < 0) {
			std::cerr << "Failed to allocate frame buffers." << std::endl;
			camera_->release();
			return false;
		}

		// Connect using the object pointer and member function
		camera_->requestCompleted.connect(this, &CameraSession::requestComplete);

		if (camera_->start() < 0) {
			std::cerr << "Failed to start camera." << std::endl;
			close();
			return false;
		}

		std::cout << "Camera opened and ready for continuous capture." << std::endl;
		return true;
	}

	bool takePhoto(int photoIndex) {
		const auto& buffers = allocator_->buffers(stream_);
		if (buffers.empty()) {
			std::cerr << "No frame buffers are available." << std::endl;
			return false;
		}

		std::unique_ptr<libcamera::Request> request = camera_->createRequest();
		if (!request || request->addBuffer(stream_, buffers[0].get()) < 0) {
			std::cerr << "Failed to create request for photo " << photoIndex << std::endl;
			return false;
		}

		{
			std::lock_guard<std::mutex> lock(frameMutex_);
			frameCaptured_ = false;
			frameSaved_ = false;
			outputFilename_ = "photo_" + std::to_string(photoIndex) + ".dng";
		}

		if (camera_->queueRequest(request.get()) < 0) {
			std::cerr << "Failed to queue request for photo " << photoIndex << std::endl;
			return false;
		}

		std::unique_lock<std::mutex> lock(frameMutex_);
		if (!frameCondition_.wait_for(lock, std::chrono::seconds(3),
									  [this] { return frameCaptured_; })) {
			std::cerr << "Timeout waiting for photo " << photoIndex << std::endl;
			return false;
		}

		if (!frameSaved_) {
			std::cerr << "Captured photo " << photoIndex << " but failed to save it." << std::endl;
			return false;
		}

		std::cout << "Successfully captured photo #" << photoIndex
				  << " to " << outputFilename_ << std::endl;
		return true;
	}

	void close() {
		if (camera_) {
			camera_->stop();
			camera_->requestCompleted.disconnect(this, &CameraSession::requestComplete);

			if (allocator_ && stream_) {
				allocator_->free(stream_);
			}
			allocator_.reset();
			camera_->release();
			camera_.reset();
		}

		if (cm_) {
			cm_->stop();
			cm_.reset();
		}
	}

private:
	static void append16(std::vector<std::uint8_t>& file, std::uint16_t value) {
		file.push_back(static_cast<std::uint8_t>(value & 0xff));
		file.push_back(static_cast<std::uint8_t>(value >> 8));
	}

	static void append32(std::vector<std::uint8_t>& file, std::uint32_t value) {
		file.push_back(static_cast<std::uint8_t>(value & 0xff));
		file.push_back(static_cast<std::uint8_t>((value >> 8) & 0xff));
		file.push_back(static_cast<std::uint8_t>((value >> 16) & 0xff));
		file.push_back(static_cast<std::uint8_t>(value >> 24));
	}

	static void set16(std::vector<std::uint8_t>& file, std::size_t offset,
					  std::uint16_t value) {
		file[offset] = static_cast<std::uint8_t>(value & 0xff);
		file[offset + 1] = static_cast<std::uint8_t>(value >> 8);
	}

	static void set32(std::vector<std::uint8_t>& file, std::size_t offset,
					  std::uint32_t value) {
		file[offset] = static_cast<std::uint8_t>(value & 0xff);
		file[offset + 1] = static_cast<std::uint8_t>((value >> 8) & 0xff);
		file[offset + 2] = static_cast<std::uint8_t>((value >> 16) & 0xff);
		file[offset + 3] = static_cast<std::uint8_t>(value >> 24);
	}

	static void appendRational(std::vector<std::uint8_t>& file,
							   std::int32_t numerator,
							   std::int32_t denominator) {
		append32(file, static_cast<std::uint32_t>(numerator));
		append32(file, static_cast<std::uint32_t>(denominator));
	}

	static void setEntry(std::vector<std::uint8_t>& file, std::size_t offset,
						 std::uint16_t tag, std::uint16_t type,
						 std::uint32_t count, std::uint32_t value) {
		set16(file, offset, tag);
		set16(file, offset + 2, type);
		set32(file, offset + 4, count);
		set32(file, offset + 8, value);
	}

	bool writeDng(const std::vector<std::uint8_t>& packed,
				 const std::string& filename) {
		if (pixelFormat_ != "SBGGR12_CSI2P") {
			std::cerr << "DNG writer currently supports SBGGR12_CSI2P, not "
					  << pixelFormat_ << "." << std::endl;
			return false;
		}

		const std::size_t packedRowBytes = (static_cast<std::size_t>(width_) * 3) / 2;
		if (stride_ < packedRowBytes || packed.size() < stride_ * height_) {
			std::cerr << "Raw buffer is smaller than the configured image layout." << std::endl;
			return false;
		}

		const std::size_t pixelBytes = static_cast<std::size_t>(width_) * height_ * 2;
		std::vector<std::uint8_t> file;
		file.reserve(4096 + pixelBytes);

		// Little-endian TIFF header. The pixel data offset is filled in below.
		file.push_back('I');
		file.push_back('I');
		append16(file, 42);
		append32(file, 8);

		const std::uint16_t entryCount = 23;
		append16(file, entryCount);
		const std::size_t ifdStart = file.size();
		file.resize(file.size() + entryCount * 12 + 4, 0);

		const std::uint32_t cfaDimensionsOffset = static_cast<std::uint32_t>(file.size());
		append16(file, 2);
		append16(file, 2);
		const std::uint32_t cfaPatternOffset = static_cast<std::uint32_t>(file.size());
		file.insert(file.end(), { 2, 1, 1, 0 });
		const std::uint32_t dngVersionOffset = static_cast<std::uint32_t>(file.size());
		file.insert(file.end(), { 1, 4, 0, 0 });
		const std::uint32_t dngBackwardOffset = static_cast<std::uint32_t>(file.size());
		file.insert(file.end(), { 1, 1, 0, 0 });
		const std::uint32_t cfaPlaneColorOffset = static_cast<std::uint32_t>(file.size());
		append16(file, 0);
		append16(file, 1);
		append16(file, 2);
		while (file.size() % 4 != 0) {
			file.push_back(0);
		}
		while (file.size() % 4 != 0) {
			file.push_back(0);
		}
		const std::uint32_t blackLevelOffset = static_cast<std::uint32_t>(file.size());
		for (std::uint32_t level : dngSettings_.black_level) {
			appendRational(file, static_cast<std::int32_t>(level), 1);
		}
		const std::uint32_t colorMatrixOffset = static_cast<std::uint32_t>(file.size());
		for (int i = 0; i < 9; ++i) {
			appendRational(file, dngSettings_.color_matrix_numerators[i],
						   dngSettings_.color_matrix_denominators[i]);
		}
		const std::uint32_t asShotNeutralOffset = static_cast<std::uint32_t>(file.size());
		for (std::uint32_t value : dngSettings_.as_shot_neutral) {
			appendRational(file, static_cast<std::int32_t>(value), 1);
		}
		const std::uint32_t makeOffset = static_cast<std::uint32_t>(file.size());
		const char make[] = "libcamera\0";
		file.insert(file.end(), make, make + sizeof(make));
		const std::uint32_t pixelOffset = static_cast<std::uint32_t>(file.size());

		std::vector<std::uint16_t> unpacked;
		unpacked.reserve(static_cast<std::size_t>(width_) * height_);
		for (std::uint32_t y = 0; y < height_; ++y) {
			const std::uint8_t* row = packed.data() + static_cast<std::size_t>(y) * stride_;
			for (std::uint32_t x = 0; x < width_; x += 2) {
				const std::size_t source = static_cast<std::size_t>(x) * 3 / 2;
				const std::uint16_t first = row[source] | ((row[source + 2] & 0x0f) << 8);
				const std::uint16_t second = row[source + 1] | ((row[source + 2] & 0xf0) << 4);
				unpacked.push_back(first);
				unpacked.push_back(second);
			}
		}

		std::uint16_t minimum = 4095;
		std::uint16_t maximum = 0;

		for (std::uint16_t sample : unpacked) {
			minimum = std::min(minimum, sample);
			maximum = std::max(maximum, sample);
		}

		std::cout << "Raw range: " << minimum << " to " << maximum << std::endl;

		for (std::uint16_t sample : unpacked) {
			append16(file, sample);
		}

		std::size_t entry = ifdStart;
		setEntry(file, entry, 256, 4, 1, width_); entry += 12;
		setEntry(file, entry, 257, 4, 1, height_); entry += 12;
		setEntry(file, entry, 258, 3, 1, 16); entry += 12;
		setEntry(file, entry, 259, 3, 1, 1); entry += 12;
		setEntry(file, entry, 262, 3, 1, 32803); entry += 12;
		setEntry(file, entry, 271, 2, sizeof(make), makeOffset); entry += 12;
		setEntry(file, entry, 273, 4, 1, pixelOffset); entry += 12;
		setEntry(file, entry, 277, 3, 1, 1); entry += 12;
		setEntry(file, entry, 278, 4, 1, height_); entry += 12;
		setEntry(file, entry, 279, 4, 1, static_cast<std::uint32_t>(pixelBytes)); entry += 12;
		setEntry(file, entry, 284, 3, 1, 1); entry += 12;
		setEntry(file, entry, 33421, 3, 2, 0x00020002); entry += 12;
		setEntry(file, entry, 33422, 1, 4, 0x00010102); entry += 12;
		setEntry(file, entry, 50706, 1, 4, 0x00000101); entry += 12;
		setEntry(file, entry, 50707, 1, 4, 0x00000101); entry += 12;
		setEntry(file, entry, 50708, 2, sizeof(make), makeOffset); entry += 12;
		setEntry(file, entry, 50710, 3, 3, cfaPlaneColorOffset); entry += 12;
		setEntry(file, entry, 50711, 3, 1, 1); entry += 12;
        setEntry(file, entry, 50714, 5, 4, blackLevelOffset); entry += 12;
        setEntry(file, entry, 50717, 4, 1, dngSettings_.white_level); entry += 12;
		setEntry(file, entry, 50721, 10, 9, colorMatrixOffset); entry += 12;
		setEntry(file, entry, 50723, 3, 1, 21); entry += 12;
		setEntry(file, entry, 50728, 5, 3, asShotNeutralOffset);
		set32(file, ifdStart + entryCount * 12, 0);

		std::ofstream output(filename, std::ios::binary);
		if (!output) {
			std::cerr << "Failed to open " << filename << " for writing." << std::endl;
			return false;
		}
		output.write(reinterpret_cast<const char*>(file.data()),
					 static_cast<std::streamsize>(file.size()));
		return static_cast<bool>(output);
	}

	bool saveDngFrame(libcamera::Request* request, const std::string& filename) {
		auto bufferIt = request->buffers().find(stream_);
		if (bufferIt == request->buffers().end()) {
			std::cerr << "Completed request did not contain the raw stream buffer." << std::endl;
			return false;
		}

		std::vector<std::uint8_t> packed;
		const auto& buffer = bufferIt->second;
		for (const auto& plane : buffer->planes()) {
			void* mapped = mmap(nullptr, plane.length, PROT_READ, MAP_SHARED,
								plane.fd.get(), plane.offset);
			if (mapped == MAP_FAILED) {
				std::cerr << "Failed to map a raw frame buffer plane." << std::endl;
				return false;
			}
			const auto* bytes = static_cast<const std::uint8_t*>(mapped);
			packed.insert(packed.end(), bytes, bytes + plane.length);
			munmap(mapped, plane.length);
		}

		return writeDng(packed, filename);
	}

	void requestComplete(libcamera::Request* request) {
		bool saved = false;
		{
			std::lock_guard<std::mutex> lock(frameMutex_);
			if (request->status() == libcamera::Request::RequestComplete) {
				saved = saveDngFrame(request, outputFilename_);
			}
			frameSaved_ = saved;
			frameCaptured_ = true;
		}
		frameCondition_.notify_one();
	}

	std::unique_ptr<libcamera::CameraManager> cm_;
	std::shared_ptr<libcamera::Camera> camera_;
	std::unique_ptr<libcamera::FrameBufferAllocator> allocator_;
	libcamera::Stream* stream_ = nullptr;
	std::mutex frameMutex_;
	std::condition_variable frameCondition_;
	std::string outputFilename_;
	CameraDngSettings dngSettings_{};
	std::string pixelFormat_;
	std::uint32_t width_ = 0;
	std::uint32_t height_ = 0;
	std::uint32_t stride_ = 0;
	bool frameCaptured_ = false;
	bool frameSaved_ = false;
};

struct CameraSessionHandle {
	CameraSession session;
};

CameraSessionHandle* camera_session_create() {
	return new CameraSessionHandle();
}

void camera_session_destroy(CameraSessionHandle* session) {
	delete session;
}

int camera_session_initialize(CameraSessionHandle* session) {
	return session != nullptr && session->session.initialize() ? 1 : 0;
}

int camera_session_set_dng_settings(CameraSessionHandle* session,
									 const CameraDngSettings* settings) {
	return session != nullptr && settings != nullptr &&
		   session->session.setDngSettings(*settings) ? 1 : 0;
}

int camera_session_open(CameraSessionHandle* session) {
	return session != nullptr && session->session.open() ? 1 : 0;
}

int camera_session_take_photo(CameraSessionHandle* session, int photoIndex) {
	return session != nullptr && session->session.takePhoto(photoIndex) ? 1 : 0;
}

void camera_session_close(CameraSessionHandle* session) {
	if (session != nullptr) {
		session->session.close();
	}
}
